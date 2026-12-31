using System;
using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// How using an action participates in the player's linear combo right now.
internal enum ComboRole { None, Starter, Continuation }

// Queries the player's live linear-combo state (ActionManager.Combo) against the Action
// sheet's ActionCombo chain. Shared by the combo and resource-gen handlers (resource
// gen is combo-gated). Reads the PRE-advance state, so callers that also advance the
// combo (ActionEffectHandler) must query before firing. Combo routes (Gnashing Fang etc.) use
// a separate system and aren't covered.
//
// All id comparisons go through GetAdjustedActionId: an action that upgrades with level
// (Hakaze->Gyofu, Split Shot->Heated Split Shot) is pressed as the upgraded id, but the
// sheet records combos against the base id — adjusting both sides makes them match
// regardless of which form the game stored, so upgraded chains combo like any other.
// Actions the sheet leaves out of a chain it does otherwise run (ComboForms) are matched by id.
internal static unsafe class PlayerCombo
{
    // Actions the sheet doesn't chain but the game combos as another. Every id in a group stands
    // for the group's base (the first): RDM's enchanted melee, whose swap is gone by the time the
    // press resolves, having spent the mana it read; Verholy, which leads into Scorch as Verflare
    // does though the sheet names only Verflare; VPR's Reaving Fangs and Maw, which open the
    // Stings and Bites as Steel Fangs and Maw do; and DRG's Raiden Thrust and Draconian Fury,
    // True Thrust and Doom Spike with Draconian Fire up, and Wheeling Thrust, which opens
    // Drakesbane as Fang and Claw does though the sheet names only Fang and Claw.
    private static readonly uint[][] ComboForms =
    [
        [7504, 7527, 45960],  // Enchanted Riposte
        [7512, 7528, 45961],  // Enchanted Zwerchhau
        [7516, 7529, 45962],  // Enchanted Redoublement
        [7525, 7526],         // Verholy
        [34606, 34607],       // Reaving Fangs
        [34614, 34615],       // Reaving Maw
        [75, 16479],          // Raiden Thrust
        [86, 25770],          // Draconian Fury
        [78, 36954],          // Lance Barrage (Vorpal Thrust above 96)
        [87, 36955],          // Spiral Blow (Disembowel above 96)
        [84, 25771],          // Heavens' Thrust (Full Thrust above 86)
        [88, 25772],          // Chaotic Spring (Chaos Thrust above 86)
        [3554, 3556],         // Wheeling Thrust
    ];

    private static readonly Dictionary<uint, uint> FormOf = BuildForms();

    private static Dictionary<uint, uint> BuildForms()
    {
        var map = new Dictionary<uint, uint>();
        foreach (var group in ComboForms)
            foreach (var id in group)
                map[id] = group[0];
        return map;
    }

    // Red Mage's enchanted melee, for which the server names the plain action (from logs); the client lights up the next
    // step by it. Enchanted Redoublement goes by its own id.
    private static readonly Dictionary<uint, uint> NamedAs = new()
    {
        [7527] = 7504, [45960] = 7504,   // Enchanted Riposte
        [7528] = 7512, [45961] = 7512,   // Enchanted Zwerchhau
    };

    // The id the server's combo marker carries for `actionId`.
    public static uint MarkerOf(uint actionId) => NamedAs.GetValueOrDefault(actionId, actionId);

    // The id `actionId` stands for in a combo: its form's base, or itself.
    private static uint ComboId(uint actionId) => FormOf.GetValueOrDefault(actionId, actionId);

    // The base and every form that stands for it: actions the combo treats as one.
    private static List<uint> EquivalentsOf(uint actionId)
    {
        var ids = new List<uint> { ComboId(actionId) };
        foreach (var (form, baseId) in FormOf)
            if (baseId == ids[0] && form != ids[0]) ids.Add(form);
        return ids;
    }

    // Actions that are the prerequisite of some action's combo — i.e. combo starters
    // and middles. Built once from the sheet (base ids; upgrades resolved at compare time).
    private static HashSet<uint>? starters;
    private static HashSet<uint> Starters => starters ??= BuildStarters();

    private static HashSet<uint> BuildStarters()
    {
        var set = new HashSet<uint>();
        foreach (var (_, prereq) in Natives.Data.ActionCombos) set.Add(prereq);
        return set;
    }

    // The action `actionId` combos from (0 = it isn't a continuation). A form has no chain of its
    // own in the sheet, so it follows what the action it stands for follows.
    private static uint PrerequisiteOf(uint actionId)
    {
        var combo = Natives.Data.Action(actionId)?.ActionCombo ?? 0;
        if (combo != 0) return combo;
        return ComboId(actionId) != actionId ? Natives.Data.Action(ComboId(actionId))?.ActionCombo ?? 0 : 0;
    }

    // Classifies how using `actionId` now participates in a linear combo: Continuation
    // (correctly follows the active combo, so it gets its bonus), Starter (begins one),
    // or None (not a combo action, or a continuation used out of order → doesn't advance).
    public static ComboRole RoleOf(uint actionId)
    {
        var am = Current();
        if (am == null) return ComboRole.None;

        var prereq = PrerequisiteOf(actionId);
        if (prereq != 0)
            return am->Combo.Timer > 0f && Same(am, am->Combo.Action, prereq)
                ? ComboRole.Continuation : ComboRole.None;

        if (IsStarter(actionId)) return ComboRole.Starter;
        foreach (var equivalent in EquivalentsOf(actionId))
            if (IsStarter(equivalent)) return ComboRole.Starter;
        return ComboRole.None;
    }

    private static bool IsStarter(uint actionId)
    {
        if (Starters.Contains(actionId)) return true;
        var am = Current();
        if (am == null) return false;
        var adjusted = Adjusted(am, actionId);
        if (adjusted == 0) return false;
        foreach (var starter in Starters)
            if (Adjusted(am, starter) == adjusted) return true;
        return false;
    }

    // True while using `actionId` correctly continues the active combo (gets its bonus).
    public static bool IsActiveContinuation(uint actionId) => Meikyo == actionId || RoleOf(actionId) == ComboRole.Continuation;

    // The weaponskill resolving now if it spends a Meikyo Shisui, which gives it its combo bonus anyhow; 0 otherwise.
    public static uint Meikyo { get; set; }

    // Whether two action ids denote the same action once level upgrades and combo forms are applied.
    private static bool Same(ActionManager* am, uint a, uint b)
        => ComboId(a) == ComboId(b) || (Adjusted(am, a) is var x and not 0 && x == Adjusted(am, b));

    // What the client swaps `actionId` to at the player's level (Hakaze -> Gyofu, True Thrust -> Raiden
    // Thrust with Draconian Fire up); 0 where the client's resolver isn't there, as in the headless tests.
    private static uint Adjusted(ActionManager* am, uint actionId)
    {
        try { return am->GetAdjustedActionId(actionId); }
        catch (InvalidOperationException) { return 0; }
    }

    // The client's ActionManager; null where the native isn't there, as in the headless tests.
    // Tests may hand it a stand-in through Swap.
    private static ActionManager* current;
    private static bool currentSet;

    private static ActionManager* Current()
    {
        if (currentSet) return current;
        try { return ActionManager.Instance(); }
        catch (InvalidOperationException) { return null; }
    }

    // Tests only: point the queries at a stand-in ActionManager, or back at the client with null.
    internal static void Swap(ActionManager* manager)
    {
        current = manager;
        currentSet = manager != null;
    }
}
