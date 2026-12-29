using System;
using System.Collections.Generic;
using RimWorld;
using RimWorldAccess.Shell;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// One armor or weapon recommendation as a row of the gear tab shows it, with the row's own
    /// Craft and Focus buttons.
    /// </summary>
    internal sealed class QmGear
    {
        private readonly Window window;
        private readonly QmMembers members;
        private readonly string overload;
        private readonly bool sharesSetMaterials;

        public readonly object Rec;
        public readonly bool IsWeapon;

        public QmGear(Window window, object rec, bool weapon, bool sharesSetMaterials)
        {
            this.window = window;
            Rec = rec;
            IsWeapon = weapon;
            this.sharesSetMaterials = sharesSetMaterials;
            members = weapon ? QmCompat.Weapon : QmCompat.Armor;
            overload = weapon ? ".Weapon" : ".Armor";
        }

        public T Get<T>(string name)
        {
            return members.Get<T>(Rec, name);
        }

        public ThingDef Def => Get<ThingDef>(IsWeapon ? "WeaponDef" : "ArmorDef");

        public Thing Existing => Get<Thing>("ExistingThing");

        public bool Owned => Existing != null;

        public bool Available => QmCompat.Main.Call<bool>(window, "IsAvailableForDisplay" + overload, Rec);

        public ThingDef Stuff => IsWeapon && Owned
            ? Get<ThingDef>("StuffDef")
            : QmCompat.Main.Call<ThingDef>(window, "StuffForDisplay" + overload, Rec);

        public bool Pinned => !IsWeapon && QmCompat.IsPinned(Def);

        public bool CanChooseMaterial => !IsWeapon && !Owned && Def.MadeFromStuff && QmCompat.Main.Get<Map>(window, "_scannedMap") != null;

        /// <summary>The name cell: the label, then what its icons, tint and tags mark.</summary>
        public string NameText(bool tagOwned)
        {
            var parts = new List<string> { Def.LabelCap };
            if (IsWeapon && Get<int>("InstanceCount") > 1)
                parts.Add("x" + Get<int>("InstanceCount"));
            if (Owned && Existing.TryGetQuality(out QualityCategory quality))
                parts.Add(quality.GetLabel());
            if (Owned && tagOwned)
                parts.Add(QmCompat.Text("Tag_Owned"));
            if (IsWeapon && Owned && Get<bool>("IsPersona"))
                parts.Add(QmCompat.Text("Tag_Persona"));
            if (Get<bool>("IsForbidden"))
                parts.Add(QmCompat.Text("Tag_Forbidden"));
            if (!IsWeapon && Get<bool>("IsTainted"))
                parts.Add(QmCompat.Text("Tag_Tainted"));
            if (Pinned)
                parts.Add(QmCompat.Text("Tag_Enforced"));
            return string.Join(", ", parts);
        }

        public string MaterialText
        {
            get
            {
                ThingDef stuff = Stuff;
                if (stuff == null)
                    return "-";
                return !IsWeapon && Get<bool>("MaterialPicked")
                    ? stuff.LabelCap.ToString() + " " + QmCompat.Text("TT_YourPick")
                    : stuff.LabelCap.ToString();
            }
        }

        /// <summary>Why the mod chose the material; its "click to choose" opening paragraph is left out.</summary>
        public string MaterialTip
        {
            get
            {
                if (!CanChooseMaterial || Get<bool>("MaterialPicked"))
                    return null;
                object variant = Get<object>("VariantOf");
                ThingDef preferred = variant != null ? QmCompat.Armor.Get<ThingDef>(variant, "StuffDef") : null;
                string tip = preferred != null
                    ? CompatText.ModArgs("QM_Tip_MaterialShared", preferred.label)
                    : CompatText.ModArgs("QM_Tip_MaterialCell", QmCompat.Evaluator.Get<int>(null, "MinCraftCount"));
                return CompatText.Flatten(CompatText.AfterFirstParagraph(tip));
            }
        }

        private int MaxAlone => QmCompat.Evaluator.Call<int>(null, "MaxCraftableCount", Def, Stuff, Find.CurrentMap);

        /// <summary>How many the stockpiles cover beside the rest of the suggested set; negative outside it.</summary>
        private int MaxInSet => sharesSetMaterials ? QmCompat.Main.Call<int>(window, "SetCraftableFor", Rec) : -1;

        private int CraftCount => IsWeapon ? 1 : Math.Max(1, QmCompat.Evaluator.Get<int>(null, "MinCraftCount"));

        /// <summary>
        /// The button's second figure, where sharing materials with the rest of the set lowers the
        /// first, and how many one press queues when that is more than one.
        /// </summary>
        public string StatusTip
        {
            get
            {
                if (Owned || !Available)
                    return null;
                int inSet = MaxInSet;
                int alone = MaxAlone;
                return CompatText.JoinSentences(new List<string>
                {
                    inSet >= 0 && inSet != alone ? "RimWorldAccess.Compat.Quartermaster.CraftAlone".Translate(alone).ToString() : null,
                    CraftCount > 1 ? QmCompat.Text("Tip_CraftN", CraftCount) : null,
                });
            }
        }

        /// <summary>The right-hand cell: Focus, Craft with how many the stockpiles cover, or what is missing.</summary>
        public string StatusText
        {
            get
            {
                if (Owned)
                    return QmCompat.Text("Focus");
                if (!Available)
                    return QmCompat.Text("NeedsReason", QmCompat.Main.Call<string>(window, "BlockReasonForDisplay" + overload, Rec));
                int inSet = MaxInSet;
                return "RimWorldAccess.Compat.Quartermaster.Craft".Translate(QmCompat.Text("Craft"), inSet >= 0 ? inSet : MaxAlone);
            }
        }

        public bool HasButton => Owned || Available;

        /// <summary>The row's hover text without its opening name line and its closing "click" line.</summary>
        public string Tooltip
        {
            get
            {
                string text = QmCompat.Main.Call<string>(null, IsWeapon ? "BuildWeaponTableTooltip" : "BuildTooltip", Rec);
                var lines = new List<string>(text.Replace("\r", "").Split('\n'));
                lines.RemoveAt(0);
                string click = CompatText.ModText("QM_TT_ClickInfoCard");
                lines.RemoveAll(line => line == click);
                return CompatText.Flatten(string.Join("\n", lines).Trim());
            }
        }

        public void OpenInfoCard()
        {
            QmCompat.OpenInfoCard(Def, Stuff, Existing);
        }

        public void OpenMaterialMenu()
        {
            QmCompat.Main.Call(window, "OpenMaterialMenu", Rec);
        }

        /// <summary>What the Focus button jumps to: the wearer or wielder, else the item itself.</summary>
        public Thing FocusTarget
        {
            get
            {
                Thing existing = Existing;
                return (existing as Apparel)?.Wearer ?? (existing?.ParentHolder as Pawn_EquipmentTracker)?.pawn ?? existing;
            }
        }

        /// <summary>The row's Craft button; <c>DrawCraftButton</c> runs the same calls inline.</summary>
        public void Craft()
        {
            int count = CraftCount;
            ThingDef stuff = Stuff;
            var bench = QmCompat.Evaluator.Call<Building_WorkTable>(null, "TryCraftBill", Get<RecipeDef>("Recipe"), Def, stuff, Find.CurrentMap, count);
            if (bench == null)
            {
                Messages.Message(CompatText.ModText("QM_Msg_NoBench"), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            string item = Def.LabelCap.ToString() + (stuff != null ? " (" + stuff.LabelCap.ToString() + ")" : "");
            Messages.Message(count > 1
                    ? CompatText.ModArgs("QM_Msg_BillAddedN", item, count, bench.LabelCap)
                    : CompatText.ModArgs("QM_Msg_BillAdded", item, bench.LabelCap),
                bench, MessageTypeDefOf.PositiveEvent, historical: false);
        }
    }
}
