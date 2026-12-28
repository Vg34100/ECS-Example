using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    public enum UIPreviewShape { None, RoundedSquare, Triangle, Diamond, Octagon, Circle, Pentagon, Hexagon, Plus, TripleDot, Bullseye, Ring, Star, Burst,
        // Glyphs for rank icons (UIPreviewIcon): appended so stored values of the older shapes keep their meaning.
        Capsule, Chevron, Slash, Bar, Arc, Fork, Hook, ThinRing }
    /// <summary>A button under the large cards: key (device-aware text), label, uses left / max (pips; max 0 = none), usable.</summary>
    public struct UICardAction
    {
        public string Key;
        public string Label;
        public int Left;
        public int Max;
        public bool Enabled;

        public UICardAction(string key, string label, int left, int max, bool enabled)
        {
            Key = key; Label = label; Left = left; Max = max; Enabled = enabled;
        }
    }

    /// <summary>A module chip on the Arcade loadout: name, state badge (EQUIPPED / OWNED), icon, colour, the detail line, rank.</summary>
    public struct UIModuleChip
    {
        public string Name;
        public string Badge;
        public UIPreviewShape Shape;
        public Color Color;
        public string Detail;
        public int Rank, MaxRank;
    }

    public struct UISelectionMenuComponent
    {
        public Rectangle Bounds;
        public string Title;
        public string[] Entries;
        public string[] Details;
        public int[] EntryEntityIds;
        public UIIconType[] EntryIcons;
        public UIPreviewShape[] EntryPreviewShapes;
        public Color[] EntryPreviewColors;
        /// <summary>Optional rank-aware icons; where one is set it replaces the entry's preview shape.</summary>
        public UIPreviewIcon[] EntryPreviewIcons;
        /// <summary>
        /// Optional outlines (closed polygons in a [-1, 1] box, nose up); where one is set it replaces the entry's preview
        /// shape on grid cards and on the loadout's hero card. The prototype owns the art (e.g. ship silhouettes).
        /// </summary>
        public Microsoft.Xna.Framework.Vector2[][] EntryOutlines;
        /// <summary>
        /// Loadout layout: the last entry is a hero card above the slots (UIMenuGeometry.LoadoutHero), e.g. the ship:
        /// kicker <see cref="LoadoutHeroKicker"/>, the entry's name, its Details line, its outline and colour.
        /// </summary>
        public bool LoadoutHero;
        public string LoadoutHeroKicker;
        /// <summary>
        /// Loadout layout, optional: a small button in the bottom-right corner (UIMenuGeometry.LoadoutCorner) with this label
        /// and a dim line under it, selected when <see cref="SelectedIndex"/> is <see cref="LoadoutCornerIndex"/>. Not part
        /// of <see cref="Entries"/>. Empty label: none.
        /// </summary>
        public string LoadoutCornerLabel;
        public string LoadoutCornerDetail;
        public int LoadoutCornerIndex;
        /// <summary>
        /// Loadout layout, optional: a second left/right stepper left of the main one (UIMenuGeometry.LoadoutSideStepper),
        /// e.g. a game mode: label, a dim line, accent and arrow states, selected when <see cref="SelectedIndex"/> is
        /// <see cref="LoadoutSideStepperIndex"/>. Not part of <see cref="Entries"/>. Index -1: none.
        /// </summary>
        public int LoadoutSideStepperIndex;
        public string LoadoutSideStepperLabel;
        public string LoadoutSideStepperDetail;
        public Color LoadoutSideStepperAccent;
        public UIStepperState LoadoutSideStepper;
        public int SelectedIndex;
        public bool Visible;
        public bool ShowControls;
        public bool HorizontalLayout;
        /// <summary>Draw as VECTOR's title-first home screen rather than a framed list.</summary>
        public bool UseHomeLayout;
        public bool UseLoadoutLayout;
        /// <summary>A vertically scrolling catalog with icon, name, description, and rank segments.</summary>
        public bool UseUpgradeTableLayout;
        /// <summary>Large full-screen three-choice card treatment for run-level upgrades.</summary>
        public bool UseLargeCardLayout;
        /// <summary>Full-screen post-run scorecard, deliberately distinct from level-up cards.</summary>
        public bool UseRunCompleteLayout;
        /// <summary>Full-screen authored mission briefing layout. With no EntryMaxRanks it draws as a plain card (title + Details[0]).</summary>
        public bool UseStoryLayout;
        /// <summary>
        /// Sectioned list with completion ticks (e.g. a mission select): Entries = rows, SettingSections = headings,
        /// SettingDisabled = locked rows, SettingValueLabels = right-hand text, EntryCurrentRanks[i] = 1 draws a tick,
        /// SideTitle = page title, StatusText = top-right note, Footnote = bottom hint. Geometry: UIMenuGeometry.Settings*.
        /// </summary>
        public bool UseMissionSelectLayout;
        /// <summary>Full-screen split shop with a scrolling purchase list and loadout recap.</summary>
        public bool UseShopLayout;
        public int GridColumns;
        public int[] EntryCurrentRanks;
        public int[] EntryMaxRanks;
        /// <summary>Rank each entry would reach if picked (level-up offers); 0 or missing = not an offer. Drawn as a highlighted pip.</summary>
        public int[] EntryOfferedRanks;
        /// <summary>Per entry: a rare upgrade (single-rank ones get a RARE tag instead of a pip).</summary>
        public bool[] EntryRare;
        /// <summary>Entries drawn as EVOLVED cards (distinct frame and tag instead of rank pips) in the large-card and upgrade-table layouts.</summary>
        public bool[] EntryEvolved;
        /// <summary>Accent of EVOLVED entries (the prototype's colour).</summary>
        public Color EvolvedAccent;
        /// <summary>Seconds the menu has been animating (fed by the game; drives gentle pulses).</summary>
        public float AnimationTime;
        /// <summary>Reduced Flashing: pulses are drawn steady.</summary>
        public bool CalmMotion;
        public int[] EntryCosts;
        public string SideTitle;
        public string SideDetails;
        /// <summary>Optional warning line (home layout draws it bottom-left), e.g. a recovered save.</summary>
        public string Footnote;
        public UIPreviewShape[] SidePreviewShapes;
        public Color[] SidePreviewColors;
        public int ScrollOffset;
        public bool UseFirmwareLayout;
        public bool UsePrinterLayout;
        public bool UsePauseLayout;
        public bool UseResultsLayout;
        public int PrinterTab;
        public int StorySP;
        public int HullLevel;
        public int PrimaryLevel;
        public int AbilityLevel;
        public int MissionDebriefKills;
        public float MissionDebriefTime;
        public int MissionDebriefShips;
        public int MissionDebriefSP;
        public string MissionDebriefName;
        /// <summary>Key bindings table: Entries are action names, BindingSlots holds two labels per action.</summary>
        public bool UseBindingsLayout;
        public string[] BindingSlots;
        /// <summary>Per slot: draw as a problem (unbound action or duplicate binding).</summary>
        public bool[] BindingSlotWarnings;
        /// <summary>Slot waiting for a key press, or -1.</summary>
        public int BindingCaptureIndex;
        /// <summary>One-line feedback under a layout (e.g. what a rebind swapped).</summary>
        public string StatusText;
        /// <summary>
        /// Settings panel: Entries are row labels, Details the description of each row. Per row: widget kind, value
        /// (0..1 for sliders, 0/1 for toggles), value text, disabled (greyed out), and an optional section heading
        /// drawn above it. Geometry in <see cref="Systems.UIMenuGeometry"/>.
        /// </summary>
        public bool UseSettingsLayout;
        public UISettingKind[] SettingKinds;
        public float[] SettingValues;
        public string[] SettingValueLabels;
        public bool[] SettingDisabled;
        public string[] SettingSections;
        /// <summary>
        /// Optional settings categories (e.g. DISPLAY, AUDIO): when set, the settings layout draws a category column on the
        /// left and only the focused row's category on the right (UIMenuGeometry.SettingsTab*). <see cref="SettingCategoryOf"/>
        /// gives each row's category; <see cref="SettingCategoryDetails"/> a short dim line under each category name.
        /// Sections inside a category draw as sub-headings. Empty: the single-list layout.
        /// </summary>
        public string[] SettingCategories;
        public string[] SettingCategoryDetails;
        public int[] SettingCategoryOf;
        /// <summary>Choice rows, optional: number of options and the current one (drawn as one pip per option). 0 = no pips.</summary>
        public int[] SettingChoiceCounts;
        public int[] SettingChoiceIndices;
        /// <summary>Optional live preview per row (drawn in the description panel while the row is focused) and its strength 0..1.</summary>
        public UISettingPreview[] SettingPreviews;
        public float[] SettingPreviewStrengths;
        /// <summary>The row whose value changed last and seconds since (the preview plays its pulse for a moment after a change).</summary>
        public int SettingPreviewRow;
        public float SettingPreviewAge;
        /// <summary>An extra highlighted line in the description panel (e.g. "No gamepad connected"). Empty: none.</summary>
        public string SettingNote;
        /// <summary>Records screens (achievements list / leaderboard): drawn from <see cref="Records"/> plus the entry arrays.</summary>
        public bool UseRecordsLayout;
        public UIRecordsView Records;
        /// <summary>Small dim label drawn above <see cref="Title"/> by layouts that support it (e.g. "CODEX" over "ENEMIES").</summary>
        public string Kicker;
        /// <summary>Optional per-entry status badge ("OWNED", "EQUIPPED", "LOCKED"), drawn as a small pill, never inside the name.</summary>
        public string[] EntryBadges;
        /// <summary>Optional small label above each entry's name ("PRIMARY" over "SPREAD SHOT", "06" beside a mission name).</summary>
        public string[] EntryKickers;
        /// <summary>Key hint row drawn at the bottom of layouts that support it (keycap + action word). Empty: the layout's default hints.</summary>
        public UIKeyHint[] Hints;
        /// <summary>
        /// Ladder list (e.g. difficulty tiers): one row per entry with EntryKickers[i] (the number), Entries[i] (name),
        /// Details[i] (one line) and EntryBadges[i] ("LOCKED" draws a lock and dims the row; "ACTIVE" / "SELECTED" tint it).
        /// Title / Kicker on top, SideTitle / SideDetails in the right panel, a BACK button. Geometry in UIMenuGeometry.LadderRow.
        /// </summary>
        public bool UseLadderLayout;
        /// <summary>Loadout layout, optional 12th entry: a left/right stepper in the bottom-left corner (Entries[11] / Details[11]).</summary>
        public UIStepperState Stepper;
        /// <summary>Run complete layout: a highlighted line in the free stat slot (e.g. "VOLTAGE 4 UNLOCKED"). Empty: none.</summary>
        public string Banner;
        /// <summary>
        /// Loadout layout: the Arcade two-column loadout (<see cref="Systems.UIArcadeMenuGeometry"/>) instead of the centred
        /// layout the Story loadout uses.
        /// </summary>
        public bool ArcadeLoadout;
        /// <summary>Arcade loadout: the run setup panel (MODE, VOLTAGE, DONE) is open over the loadout.</summary>
        public bool RunSetupOpen;
        /// <summary>Shop layout: the module inventory grid (CONFIRM equips owned modules) instead of the shop catalogue.</summary>
        public bool ShopEquipMode;
        /// <summary>
        /// Large card layout: buttons under the cards (e.g. REROLL, BANISH), each with its key, a label and uses left as
        /// segmented pips (<see cref="Systems.UIMenuGeometry.CardAction"/>). Empty: none.
        /// </summary>
        public UICardAction[] CardActions;
        /// <summary>Large card layout: the card action under the pointer (drawn hot), or -1.</summary>
        public int HoveredCardAction;
        /// <summary>
        /// Arcade loadout: the module chips (every owned module, five per row), drawn at <see cref="Systems.UILoadoutPart.ModuleChip"/>
        /// parts; the focused one's name and line show in the detail box.
        /// </summary>
        public UIModuleChip[] LoadoutModules;
        /// <summary>Upgrade-table layout: no rank pips (rows that are not progress, e.g. a leaderboard).</summary>
        public bool HideTablePips;
        /// <summary>
        /// Run-complete layout, optional: a result card drawn instead of the "defeated by" picture (e.g. a daily run's
        /// date, seed, score...): label/value rows and a share code line. Empty labels: none.
        /// </summary>
        public string[] ResultCardLabels;
        public string[] ResultCardValues;
        public string ResultCardCode;
        /// <summary>Run-complete layout: the label over <see cref="Banner"/> (null = "UNLOCKED").</summary>
        public string BannerLabel;
        /// <summary>
        /// Results layout (debrief), optional: a medal strip under the bonuses. One entry per medal: its label, a state
        /// (0 missed, 1 earned on an earlier run, 2 earned now), a reveal 0..1 (pops in; null = all shown) and a rule line.
        /// Empty labels: no strip. <see cref="ResultScoreValue"/> is drawn as a stat row above it when set.
        /// </summary>
        public string[] ResultMedalLabels;
        public int[] ResultMedalStates;
        public float[] ResultMedalReveal;
        public string[] ResultMedalRules;
        public UIPreviewShape[] ResultMedalShapes;
        public string ResultMedalTitle;
        public string ResultMedalNote;
        public string ResultScoreLabel;
        public string ResultScoreValue;
        public string ResultScoreNote;
        public Color ResultMedalAccent;

        public UISelectionMenuComponent(Rectangle bounds, string title)
        {
            Bounds = bounds;
            Title = title;
            Entries = System.Array.Empty<string>();
            Details = System.Array.Empty<string>();
            EntryEntityIds = System.Array.Empty<int>();
            EntryIcons = System.Array.Empty<UIIconType>();
            EntryPreviewShapes = System.Array.Empty<UIPreviewShape>();
            EntryPreviewColors = System.Array.Empty<Color>();
            EntryPreviewIcons = System.Array.Empty<UIPreviewIcon>();
            SelectedIndex = 0;
            Visible = false;
            ShowControls = true;
            HorizontalLayout = false;
            UseHomeLayout = false;
            UseLoadoutLayout = false;
            UseUpgradeTableLayout = false;
            UseLargeCardLayout = false;
            UseRunCompleteLayout = false;
            UseStoryLayout = false;
            UseMissionSelectLayout = false;
            UseShopLayout = false;
            UseFirmwareLayout = false;
            UsePrinterLayout = false;
            UsePauseLayout = false;
            UseResultsLayout = false;
            UseLadderLayout = false;
            Stepper = default;
            Banner = null;
            ArcadeLoadout = false;
            RunSetupOpen = false;
            ShopEquipMode = false;
            CardActions = System.Array.Empty<UICardAction>();
            HoveredCardAction = -1;
            LoadoutModules = System.Array.Empty<UIModuleChip>();
            HideTablePips = false;
            ResultCardLabels = System.Array.Empty<string>();
            ResultMedalLabels = System.Array.Empty<string>();
            ResultMedalStates = System.Array.Empty<int>();
            ResultMedalReveal = null;
            ResultMedalRules = System.Array.Empty<string>();
            ResultMedalShapes = System.Array.Empty<UIPreviewShape>();
            ResultMedalTitle = null;
            ResultMedalNote = null;
            ResultScoreLabel = null;
            ResultScoreValue = null;
            ResultScoreNote = null;
            ResultMedalAccent = default;
            ResultCardValues = System.Array.Empty<string>();
            ResultCardCode = null;
            BannerLabel = null;
            ScrollOffset = 0;
            PrinterTab = 0;
            StorySP = 0;
            HullLevel = 0;
            PrimaryLevel = 0;
            AbilityLevel = 0;
            MissionDebriefKills = 0;
            MissionDebriefTime = 0f;
            MissionDebriefShips = 3;
            MissionDebriefSP = 0;
            MissionDebriefName = string.Empty;
            UseBindingsLayout = false;
            BindingSlots = System.Array.Empty<string>();
            BindingSlotWarnings = System.Array.Empty<bool>();
            BindingCaptureIndex = -1;
            StatusText = string.Empty;
            UseSettingsLayout = false;
            SettingKinds = System.Array.Empty<UISettingKind>();
            SettingValues = System.Array.Empty<float>();
            SettingValueLabels = System.Array.Empty<string>();
            SettingDisabled = System.Array.Empty<bool>();
            SettingSections = System.Array.Empty<string>();
            SettingCategories = System.Array.Empty<string>();
            SettingCategoryDetails = System.Array.Empty<string>();
            SettingCategoryOf = System.Array.Empty<int>();
            SettingChoiceCounts = System.Array.Empty<int>();
            SettingChoiceIndices = System.Array.Empty<int>();
            SettingPreviews = System.Array.Empty<UISettingPreview>();
            SettingPreviewStrengths = System.Array.Empty<float>();
            SettingPreviewRow = -1;
            SettingPreviewAge = 99f;
            SettingNote = string.Empty;
            UseRecordsLayout = false;
            Records = default;
            Kicker = string.Empty;
            EntryBadges = System.Array.Empty<string>();
            EntryKickers = System.Array.Empty<string>();
            Hints = System.Array.Empty<UIKeyHint>();
            GridColumns = 0;
            EntryOutlines = System.Array.Empty<Microsoft.Xna.Framework.Vector2[]>();
            LoadoutHero = false;
            LoadoutHeroKicker = string.Empty;
            LoadoutCornerLabel = string.Empty;
            LoadoutCornerDetail = string.Empty;
            LoadoutCornerIndex = -1;
            LoadoutSideStepperIndex = -1;
            LoadoutSideStepperLabel = string.Empty;
            LoadoutSideStepperDetail = string.Empty;
            LoadoutSideStepperAccent = Color.White;
            LoadoutSideStepper = default;
            EntryCurrentRanks = System.Array.Empty<int>();
            EntryMaxRanks = System.Array.Empty<int>();
            EntryOfferedRanks = System.Array.Empty<int>();
            EntryRare = System.Array.Empty<bool>();
            EntryEvolved = System.Array.Empty<bool>();
            EvolvedAccent = Color.White;
            AnimationTime = 0f;
            CalmMotion = false;
            EntryCosts = System.Array.Empty<int>();
            SideTitle = string.Empty;
            SideDetails = string.Empty;
            Footnote = string.Empty;
            SidePreviewShapes = System.Array.Empty<UIPreviewShape>();
            SidePreviewColors = System.Array.Empty<Color>();
        }
    }

    /// <summary>Arrow states of a stepper row: which way it can move, and whether the next value is locked (drawn with a lock).</summary>
    public struct UIStepperState
    {
        public bool CanDecrease;
        public bool CanIncrease;
        public bool NextLocked;
    }
}
