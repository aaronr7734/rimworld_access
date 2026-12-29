using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimWorldAccess.Shell
{
    // The gear lists, the row actions, and the set totals.
    internal sealed partial class QmMainScope
    {
        // MainTabWindow_BestArmor's own row metrics.
        private const float RowHeight = 30f;
        private const float SectionHeight = 22f;
        private const float OwnedHeaderHeight = 28f;

        private const int ArmorColumns = 7;
        private const int MaterialColumn = 2;

        private sealed class GearRow
        {
            public QmGear Gear;
            public string Section;
            public float Top;

            /// <summary>Buffs view: the stat this row belongs to and its value here; a group has no gear.</summary>
            public StatDef Stat;
            public float Value;
        }

        private sealed class SummaryRow
        {
            public string Label;
            public string Value;
            public string Extras;
            public string Section;

            /// <summary>The part's box, offset from the diagram's top center; empty outside the diagram.</summary>
            public Rect Box;

            /// <summary>A bonus's place in the three-column scroll list; the shortage warning has none.</summary>
            public int Column = -1;
            public float Top;
        }

        // DrawBodyDiagram's own boxes; arms and hands have a second one on the other side.
        private static readonly (string Part, Rect Box)[] DiagramParts =
        {
            ("Head", new Rect(-22f, 18f, 44f, 22f)),
            ("Torso", new Rect(-24f, 44f, 48f, 30f)),
            ("Arms", new Rect(-70f, 44f, 38f, 30f)),
            ("Hands", new Rect(-70f, 78f, 38f, 20f)),
            ("Legs", new Rect(-24f, 102f, 48f, 28f)),
            ("Feet", new Rect(-22f, 134f, 44f, 20f)),
        };

        private const float StatRowHeight = 20f;

        private readonly List<GearRow> gear = new List<GearRow>();
        private readonly List<GearRow> onMap = new List<GearRow>();
        private readonly List<SummaryRow> summary = new List<SummaryRow>();
        private Rect diagramRect;
        private Rect bonusesRect;
        private int scrolledPreset = -1;

        // ---- Building ----

        private void BuildGear()
        {
            gear.Clear();
            onMap.Clear();
            float top = 0f;
            if (view == View.Armor)
            {
                Main.Call(window, "EnsureArmorRowLayout");
                var sections = Main.Get<List<string>>(window, "_rowSectionsCache");
                var map = Main.Get<System.Collections.IDictionary>(window, "_rowSectionMap");
                foreach (string key in sections)
                    AddSection(gear, QmCompat.Texts.Call<string>(null, "BodySection", key), map[key], false, SectionHeight, ref top);
                if (Flag("showCrafted"))
                    AddSection(onMap, null, Main.Get<object>(window, "ownedArmorSet"), false, OwnedHeaderHeight, ref top);
                return;
            }
            if (view == View.Weapons)
            {
                Main.Call(window, "EnsureWeaponRowLayout");
                foreach (object section in QmCompat.ListOf(Main.Get<object>(window, "_wSections")))
                    AddSection(gear, QmCompat.Item<string>(section, 0).ToLower().CapitalizeFirst(), QmCompat.Item<object>(section, 1), true, SectionHeight, ref top);
                return;
            }
            FoldGroupsOnce();
            MirrorTree(buffs, GearRegion, QmCompat.ListOf(Main.Call(window, "FilteredBuffGroups")).ConvertAll(BuffGroup));
        }

        private TreeMirrorNode BuffGroup(object group)
        {
            var stat = QmCompat.Item<StatDef>(group, 0);
            object raw = QmCompat.Item<object>(group, 1);
            List<object> items = QmCompat.ListOf(raw);
            return new TreeMirrorNode
            {
                Key = stat,
                Label = stat.LabelCap,
                Payload = new GearRow { Stat = stat, Section = stat.LabelCap + " (" + items.Count + ")" },
                Source = raw,
                SourceStamp = items.Count,
                BuildChildren = () => items.ConvertAll(item => BuffItem(stat, item)),
                IsOpen = () => !BuffFolds().Contains(stat.defName),
                // MUTATION-C: mirrors DrawGroupedUtilityRows' header click on _buffCollapsed, inline in the draw.
                SetOpen = delegate(bool open)
                {
                    if (open)
                        BuffFolds().Remove(stat.defName);
                    else
                        BuffFolds().Add(stat.defName);
                },
            };
        }

        private TreeMirrorNode BuffItem(StatDef stat, object item)
        {
            object weapon = QmCompat.Buff.Get<object>(item, "Weapon");
            var row = new GearRow
            {
                Gear = new QmGear(window, weapon ?? QmCompat.Buff.Get<object>(item, "Apparel"), weapon != null, sharesSetMaterials: false),
                Stat = stat,
                Value = QmCompat.Buff.Get<float>(item, "Value"),
            };
            // The records are remade on every rescan, so the item itself is the key.
            return new TreeMirrorNode { Key = (row.Gear.Def, row.Gear.Existing, row.Gear.Stuff), Label = row.Gear.Def.LabelCap, Payload = row };
        }

        protected override TreePanel PanelFor(int region)
        {
            return region == GearRegion && view == View.Buffs ? buffs : null;
        }

        /// <summary>A line saying why, in place of an empty tree.</summary>
        protected override int PrefixRowCountFor(int region)
        {
            return PanelFor(region) != null && buffs.Tree.Count == 0 ? 1 : 0;
        }

        protected override ElementDescription DescribePrefixRow(int region, int index)
        {
            return new ElementDescription { Label = EmptyMessage(), ReadOnly = true };
        }

        protected override void ActivatePrefixRow(int region, int index)
        {
            AnnounceCurrentItem();
        }

        private void AddSection(List<GearRow> rows, string section, object recs, bool weapons, float headerHeight, ref float top)
        {
            top += headerHeight;
            foreach (object rec in QmCompat.ListOf(recs))
            {
                rows.Add(new GearRow { Gear = new QmGear(window, rec, weapons, sharesSetMaterials: !weapons), Section = section, Top = top });
                top += RowHeight;
            }
        }

        private HashSet<string> BuffFolds()
        {
            return Main.Get<HashSet<string>>(window, "_buffCollapsed");
        }

        private void FoldGroupsOnce()
        {
            if (ReferenceEquals(foldedWindow, window) || !Main.Get<string>(window, "_buffSearch").NullOrEmpty())
                return;
            foldedWindow = window;
            // MUTATION-C: mirrors DrawGroupedUtilityRows' header click on _buffCollapsed, inline in the draw.
            foreach (object group in QmCompat.ListOf(Main.Get<object>(window, "groupedUtility")))
                BuffFolds().Add(QmCompat.Item<StatDef>(group, 0).defName);
        }

        private List<GearRow> RowsOf(int region)
        {
            return region == GearRegion ? gear : region == OnMapRegion ? onMap : null;
        }

        private GearRow CursorGearRow()
        {
            if (CursorInTreeRegion)
                return MirrorNodeOf(CurrentTreeItem())?.Payload as GearRow;
            List<GearRow> rows = RowsOf(Model.RegionIndex);
            int row = CursorRow();
            return rows != null && row >= 0 && row < rows.Count ? rows[row] : null;
        }

        private QmGear CursorGear()
        {
            return CursorGearRow()?.Gear;
        }

        // ---- Presentation ----

        protected override int ContentItemCount(int region)
        {
            switch (region)
            {
                case GearRegion: return view == View.Buffs ? base.ContentItemCount(region) : Mathf.Max(gear.Count, 1);
                case OnMapRegion: return onMap.Count;
                case SummaryRegion: return summary.Count;
                default: return base.ContentItemCount(region);
            }
        }

        protected override int ContentColumnCount(int region)
        {
            if (region == OnMapRegion)
                return onMap.Count > 0 ? ArmorColumns : 0;
            if (region != GearRegion || gear.Count == 0 || view == View.Buffs)
                return 0;
            return view == View.Armor ? ArmorColumns : WeaponColumnCount + 1;
        }

        protected override TableColumnInfo ContentColumnInfo(int region, int column)
        {
            if (region == GearRegion && view == View.Weapons)
                return WeaponColumnInfo(column);
            switch (column)
            {
                case 0: return new TableColumnInfo(QmCompat.Caption("Col_Armor"));
                case 1: return new TableColumnInfo(QmCompat.Caption("Col_Slot"));
                case MaterialColumn: return new TableColumnInfo(QmCompat.Caption("Col_Material"));
                case 3: return new TableColumnInfo(QmCompat.Caption("Col_Sharp"));
                case 4: return new TableColumnInfo(QmCompat.Caption("Col_Blunt"));
                case 5: return new TableColumnInfo(QmCompat.Caption("Col_Heat"));
                default: return new TableColumnInfo(QmCompat.Caption("Col_Status"));
            }
        }

        protected override ElementRole ContentCellRole(int region, int row, int column, TableColumnInfo info)
        {
            QmGear item = RowsOf(region)[row].Gear;
            if (column == ContentColumnCount(region) - 1 && item.HasButton)
                return ElementRole.Button;
            return !item.IsWeapon && column == MaterialColumn && item.CanChooseMaterial ? ElementRole.ComboBox : ElementRole.None;
        }

        protected override string ContentCellText(int region, int row, int column)
        {
            QmGear item = RowsOf(region)[row].Gear;
            if (column == ContentColumnCount(region) - 1)
                return item.StatusText;
            if (column == 0)
                return item.NameText(tagOwned: region == GearRegion);
            if (item.IsWeapon)
                return column == 1 ? item.MaterialText : WeaponCell(item, column);
            switch (column)
            {
                case 1: return SlotText(item.Def);
                case MaterialColumn: return item.MaterialText;
                default: return item.Get<float>(column == 3 ? "SharpRating" : column == 4 ? "BluntRating" : "HeatRating").ToStringPercent("F0");
            }
        }

        protected override string ContentCellTip(int region, int row, int column)
        {
            QmGear item = RowsOf(region)[row].Gear;
            if (column == 0)
                return item.Tooltip;
            if (column == ContentColumnCount(region) - 1)
                return item.StatusTip;
            return !item.IsWeapon && column == MaterialColumn ? item.MaterialTip : null;
        }

        protected override string ContentRowPrefix(int region, int row)
        {
            return region == GearRegion ? sectionPrefix.Cross(gear[row].Section) : null;
        }

        /// <summary>The slot column abbreviates extra body parts to plus signs; every part and layer is named here.</summary>
        private static string SlotText(ThingDef def)
        {
            var parts = new List<string>();
            if (def.apparel?.bodyPartGroups != null)
                parts.AddRange(def.apparel.bodyPartGroups.Select(g => g.LabelCap.ToString()));
            string layers = def.apparel?.layers == null ? "" : string.Join(", ", def.apparel.layers.Select(l => l.LabelCap.ToString()));
            return string.Join(", ", parts) + (layers.Length > 0 ? ". " + layers : "");
        }

        protected override ElementDescription DescribeContentItem(int region, int index)
        {
            var d = new ElementDescription();
            if (region == SummaryRegion)
            {
                SummaryRow row = summary[index];
                d.Label = row.Label;
                d.Value = row.Value;
                d.Extras = row.Extras;
                d.ReadOnly = true;
                return d;
            }
            List<GearRow> rows = PanelFor(region) == null ? RowsOf(region) : null;
            if (rows == null)
                return base.DescribeContentItem(region, index);
            if (index >= rows.Count)
            {
                d.Label = EmptyMessage();
                d.ReadOnly = true;
                return d;
            }
            d.Label = rows[index].Gear.Def.LabelCap;
            return d;
        }

        protected override ElementDescription DescribeTreeNode(InspectionTreeItem item)
        {
            var d = new ElementDescription();
            var row = (GearRow)MirrorNodeOf(item).Payload;
            if (row.Gear == null)
            {
                d.Label = row.Section;
                d.Role = ElementRole.TreeItem;
                d.Expanded = item.IsExpanded;
                return d;
            }
            d.Label = row.Gear.NameText(tagOwned: true);
            d.Value = row.Value.ToStringByStyle(row.Stat.toStringStyle, ToStringNumberSense.Offset);
            d.KeepsAccept = true;
            d.Extras = CompatText.JoinSentences(new List<string>
            {
                row.Gear.IsWeapon ? CompatText.Flatten(Main.Call<string>(null, "WeaponBuffStats", row.Gear.Rec)) : SlotText(row.Gear.Def),
                row.Gear.MaterialText == "-" ? null : row.Gear.MaterialText,
                row.Gear.StatusText,
                row.Gear.StatusTip,
                row.Gear.Tooltip,
            });
            return d;
        }

        protected override void ActivateTreeNode(InspectionTreeItem item)
        {
            if (item.IsExpandable)
                PerformActivateExpandToggle(item);
            else
                OpenRowMenu(((GearRow)MirrorNodeOf(item).Payload).Gear);
        }

        protected override string ContentRowSearchText(int region, int row)
        {
            List<GearRow> rows = PanelFor(region) == null ? RowsOf(region) : null;
            return rows != null && row >= 0 && row < rows.Count
                ? rows[row].Gear.Def.LabelCap.ToString()
                : base.ContentRowSearchText(region, row);
        }

        protected override string AnnouncePrefix(int region, int index)
        {
            return region == SummaryRegion ? sectionPrefix.Cross(summary[index].Section) : base.AnnouncePrefix(region, index);
        }

        protected override string SectionOf(int region, int row)
        {
            if (region == SummaryRegion)
                return row < summary.Count ? summary[row].Section : null;
            return region == GearRegion && row < gear.Count ? gear[row].Section : null;
        }

        /// <summary>DrawEmptyMessage's text; the window composes it while drawing.</summary>
        private string EmptyMessage()
        {
            bool all = Flag("showUnavailable");
            string search = Main.Get<string>(window, "_buffSearch");
            var parts = new List<string>();
            switch (view)
            {
                case View.Weapons:
                    parts.Add(QmCompat.Text(all ? "Empty_NoWeaponDefs" : "Empty_NoWeaponsCraftable"));
                    if (QmCompat.ListOf(Main.Get<object>(window, "_wTypeOff")).Count > 0)
                        parts.Add(QmCompat.Text("Empty_WeaponFilterHint"));
                    return CompatText.JoinSentences(parts);
                case View.Buffs:
                    if (!search.NullOrEmpty() && QmCompat.ListOf(Main.Get<object>(window, "groupedUtility")).Count > 0)
                        return QmCompat.Text("NoBuffsMatch", search);
                    parts.Add(QmCompat.Text(all ? "Empty_NoItemsWithStat" : "Empty_NoCraftableWithStat", ViewLabel()));
                    break;
                default:
                    parts.Add(QmCompat.Text(all ? "Empty_NoArmorDefs" : "Empty_NoArmorCraftable"));
                    break;
            }
            if (QmCompat.Wearer.Get<object>(null, "Current") != null)
                parts.Add(QmCompat.Text("Empty_WearerHint", QmCompat.Wearer.Get<string>(null, "CurrentLabel")));
            object preset = Main.Get<object>(window, "activePreset");
            if (view == View.Armor && preset != null && QmCompat.Preset.Get<bool>(preset, "NudistSafe"))
                parts.Add(QmCompat.Text(QmCompat.Preset.Get<bool>(preset, "NudistStrict") ? "Empty_NudistHintStrict" : "Empty_NudistHint"));
            return CompatText.JoinSentences(parts);
        }

        // ---- Weapon columns ----

        private static List<object> WeaponColumnTuples => QmCompat.ListOf(Main.Get<object>(null, "WeaponColumns"));

        private static int WeaponColumnCount => WeaponColumnTuples.Count;

        private static TableColumnInfo WeaponColumnInfo(int column)
        {
            List<object> columns = WeaponColumnTuples;
            if (column >= columns.Count)
                return new TableColumnInfo(QmCompat.Caption("Col_Status"));
            object kind = QmCompat.Item<object>(columns[column], 0);
            string tip = kind.ToString() == "Name" ? null : CompatText.Flatten(QmCompat.Item<string>(columns[column], 3));
            return new TableColumnInfo(WeaponColumnLabel(kind.ToString()), tip, sortable: true);
        }

        /// <summary>The headers are cut to fit ("DMG", "aC"), so the game's own names for the same figures stand in.</summary>
        private static string WeaponColumnLabel(string kind)
        {
            switch (kind)
            {
                case "Ap": return "ArmorPenetration".Translate();
                case "Damage": return "Damage".Translate();
                case "Range": return "Range".Translate();
                case "AccT": return StatDefOf.AccuracyTouch.LabelCap;
                case "AccS": return StatDefOf.AccuracyShort.LabelCap;
                case "AccM": return StatDefOf.AccuracyMedium.LabelCap;
                case "AccL": return StatDefOf.AccuracyLong.LabelCap;
                case "Burst": return "BurstShotCount".Translate();
                case "Mass": return StatDefOf.Mass.LabelCap;
                case "Value": return StatDefOf.MarketValue.LabelCap;
                case "Dps": return CompatText.ModText("QM_WCol_Dps");
                default: return QmCompat.Caption("WCol_" + (kind == "Name" ? "Weapon" : kind));
            }
        }

        private static string WeaponCell(QmGear item, int column)
        {
            object kind = QmCompat.Item<object>(WeaponColumnTuples[column], 0);
            string text = Main.Call<string>(null, "FormatWeaponCell", item.Rec, kind);
            if (!kind.ToString().StartsWith("Acc") || !item.Get<bool>("IsRanged"))
                return text;
            // The window greys an accuracy the weapon cannot shoot at.
            float distance = Main.Call<float>(null, "BandDistance", kind);
            return QmCompat.Evaluator.Call<bool>(null, "BandReachable", item.Rec, distance)
                ? text
                : "RimWorldAccess.Compat.Quartermaster.OutOfRange".Translate(text).ToString();
        }

        protected override bool TryGetLiveSort(int region, out int column, out bool descending)
        {
            column = -1;
            descending = false;
            if (region != GearRegion || view != View.Weapons)
                return false;
            object current = Main.Get<object>(window, "_wSortCol");
            column = WeaponColumnTuples.FindIndex(c => QmCompat.Item<object>(c, 0).Equals(current));
            descending = Flag("_wSortDesc");
            return true;
        }

        protected override int ApplyContentSort(int region, int column, SortCycleResult cycle, int currentRow)
        {
            object tracked = currentRow >= 0 && currentRow < gear.Count ? gear[currentRow].Gear.Rec : null;
            bool cleared = cycle == SortCycleResult.Cleared;
            List<object> columns = WeaponColumnTuples;
            object kind = cleared
                ? columns.Select(c => QmCompat.Item<object>(c, 0)).First(k => k.ToString() == "Score")
                : QmCompat.Item<object>(columns[column], 0);
            // MUTATION-C: mirrors DrawWeaponColumnHeaders' header click; cleared is the window's own default, best score first.
            Main.Set(window, "_wSortCol", kind);
            Main.Set(window, "_wSortDesc", cleared || cycle == SortCycleResult.SortedDescending);
            BuildGear();
            return tracked == null ? 0 : gear.FindIndex(row => ReferenceEquals(row.Gear.Rec, tracked));
        }

        // ---- Row actions ----

        protected override bool ActivateContentCell(int region, int row, int column)
        {
            QmGear item = RowsOf(region)[row].Gear;
            if (!item.IsWeapon && column == MaterialColumn && item.CanChooseMaterial)
                item.OpenMaterialMenu();
            else if (column == ContentColumnCount(region) - 1 && item.HasButton)
                PressButton(item);
            else
                OpenRowMenu(item);
            return true;
        }

        protected override void ActivateContentItem(int region, int index)
        {
            if (Controls(region) != null || PanelFor(region) != null)
                base.ActivateContentItem(region, index);
            else
                AnnounceCurrentItem();
            NoteRecommendations();
        }

        protected override void AdjustContentItem(int region, int index, int direction)
        {
            base.AdjustContentItem(region, index, direction);
            NoteRecommendations();
        }

        /// <summary>Craft queues the bill; Focus closes the tab on the item's cell, and Escape comes back to this row.</summary>
        private void PressButton(QmGear item)
        {
            if (!item.Owned)
            {
                item.Craft();
                return;
            }
            Thing target = item.FocusTarget;
            if (!CameraJumper.CanJump(target))
            {
                // The list is as old as its last scan: the item can be gone, or away with a caravan.
                TolkHelper.Speak("RimWorldAccess.Compat.Quartermaster.NotOnMap".Loc(item.Def.LabelCap));
                return;
            }
            if (target.MapHeld == null)
            {
                Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
                CameraJumper.TryJumpAndSelect(target);
                return;
            }
            MainButtonDef tab = ((MainTabWindow)window).def;
            var cursor = new QmReturnCursor { Region = Model.RegionIndex, Column = Model.CurrentTable?.ColumnIndex ?? 0, Thing = item.Existing, Stat = CursorGearRow()?.Stat };
            CameraJumper.TryJumpAndSelect(target);
            ScreenReturn.Arm(ScreenReturn.Binding.Map, Name, cursor, () => MainTabWindowLink.EnsureTabOpen(tab.defName));
            Find.MainTabsRoot.EscapeCurrentTab(playSound: false);
            MapNavigationState.CurrentCursorPosition = target.PositionHeld;
            MapNavigationState.SpeakJumpedTo(target is Pawn pawn ? pawn.LabelShortCap : target.LabelCap);
        }

        private bool LandOnReturn()
        {
            if (!ScreenReturn.TryTakeCursor(Name, out QmReturnCursor cursor))
                return false;
            Model.MoveToRegion(cursor.Region);
            if (PanelFor(cursor.Region) != null)
            {
                int item = buffs.Tree.Visible.ToList().FindIndex(i =>
                    MirrorNodeOf(i).Payload is GearRow line && line.Stat == cursor.Stat && line.Gear?.Existing == cursor.Thing);
                Model.CurrentRegion?.MoveTo(Mathf.Max(item, 0));
                return true;
            }
            int row = RowsOf(cursor.Region).FindIndex(r => r.Gear.Existing == cursor.Thing);
            TableModel table = Model.CurrentTable;
            Model.CurrentRegion?.MoveTo(Mathf.Max(row, 0) + (table != null ? 1 : 0));
            table?.MoveToColumn(cursor.Column);
            return true;
        }

        private bool CanHide(QmGear item)
        {
            // Only the armor rows draw the hide button.
            return item != null && view == View.Armor;
        }

        private void ConfirmHide(QmGear item)
        {
            ThingDef def = item.Def;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(CompatText.ModArgs("QM_Confirm_HideItem", def.LabelCap), delegate
            {
                // DrawRowExcludeButton.DoExclude's calls.
                QmCompat.HiddenGear.Call(null, "Exclude", def.defName);
                Messages.Message(CompatText.ModArgs("QM_Msg_ItemHidden", def.LabelCap), MessageTypeDefOf.TaskCompletion, historical: false);
                Main.Call(window, "HardRefresh");
            }));
        }

        private void Unpin(QmGear item)
        {
            // DrawRowUnpinButton's calls.
            QmCompat.Pins.Call(null, "Unenforce", item.Def.defName);
            Messages.Message(CompatText.ModArgs("QM_Msg_ItemUnpinned", item.Def.LabelCap), MessageTypeDefOf.TaskCompletion, historical: false);
            Main.Call(window, "HardRefresh");
        }

        private void OpenRowMenu(QmGear item)
        {
            var options = new List<FloatMenuOption>();
            if (item.HasButton)
                options.Add(new FloatMenuOption(item.StatusText, () => PressButton(item)));
            if (item.CanChooseMaterial)
                options.Add(new FloatMenuOption("RimWorldAccess.Compat.Quartermaster.ChooseMaterial".Translate(), item.OpenMaterialMenu));
            if (view == View.Armor && item.Pinned)
                options.Add(new FloatMenuOption(QmCompat.Text("Picker_Unpin"), () => Unpin(item)));
            if (CanHide(item))
                options.Add(new FloatMenuOption("RimWorldAccess.Compat.Quartermaster.HideItem".Translate(), () => ConfirmHide(item)));
            options.Add(new FloatMenuOption("RimWorldAccess.UI.GenericWindow.InfoCardButton".Translate(), item.OpenInfoCard));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        // ---- Set totals ----

        private void BuildSummary()
        {
            summary.Clear();
            if (view != View.Armor || Flag("showUnavailable"))
                return;
            object set = Main.Get<object>(window, "CurrentArmorSet");
            int copies = QmCompat.Evaluator.Get<int>(null, "MinCraftCount");
            float cap = QmCompat.Evaluator.Get<float>(null, "ArmorCap");

            List<object> shortfalls = QmCompat.ListOf(Main.Call(window, "SetShortfalls", set));
            if (shortfalls.Count > 0)
            {
                string names = string.Join(", ", shortfalls.Select(s => QmCompat.Item<ThingDef>(s, 0).label));
                string lines = string.Join("\n", shortfalls.Select(s => CompatText.ModArgs("QM_SetShortLine",
                    QmCompat.Item<ThingDef>(s, 0).LabelCap, QmCompat.Item<int>(s, 1), QmCompat.Item<int>(s, 2))));
                summary.Add(new SummaryRow
                {
                    Label = copies > 1 ? QmCompat.Text("SetShortN", copies, names) : QmCompat.Text("SetShort", names),
                    Extras = QmCompat.Text("Tip_SetShort", copies, lines),
                });
            }

            string diagram = QmCompat.Caption("ArmorPerBodyPart");
            var totals = (System.Collections.IDictionary)Main.Call(null, "GetBodyPartArmorTotals", set);
            foreach ((string part, Rect box) in DiagramParts)
            {
                object figures = totals[part];
                float sharp = QmCompat.Item<float>(figures, 0);
                summary.Add(new SummaryRow
                {
                    Label = QmCompat.Text("Part_" + part),
                    Value = "RimWorldAccess.Compat.Quartermaster.Ratings".Translate(sharp.ToStringPercent("F0"),
                        QmCompat.Item<float>(figures, 1).ToStringPercent("F0"), QmCompat.Item<float>(figures, 2).ToStringPercent("F0")),
                    Extras = sharp > 0f && sharp >= cap ? QmCompat.Text("AtCap", cap.ToStringPercent("F0")) : null,
                    Section = diagram,
                    Box = box,
                });
            }

            object groups = Main.Call(window, "BuildStatDisplayGroups");
            var combined = (Dictionary<StatDef, float>)Main.Call(window, "GetCombinedStats", set, groups);
            var tops = new float[3];
            foreach (object group in QmCompat.ListOf(groups))
            {
                string section = QmCompat.StatGroup.Get<string>(group, "Name");
                int column = Mathf.Clamp(QmCompat.StatGroup.Get<int>(group, "ColumnHint"), 0, 2);
                float first = tops[column] += SectionHeight;
                foreach (object entry in QmCompat.ListOf(QmCompat.StatGroup.Get<object>(group, "Stats")))
                {
                    var stat = QmCompat.Item<StatDef>(entry, 0);
                    if (!combined.TryGetValue(stat, out float value) || Mathf.Abs(value) <= 0.0001f)
                        continue;
                    summary.Add(new SummaryRow
                    {
                        Label = stat.LabelCap,
                        Value = value.ToStringByStyle(stat.toStringStyle, ToStringNumberSense.Offset),
                        Extras = CompatText.Flatten(stat.description),
                        Section = section,
                        Column = column,
                        Top = tops[column],
                    });
                    tops[column] += StatRowHeight;
                }
                // A group with nothing to show still draws a dash.
                tops[column] = Mathf.Max(tops[column], first + StatRowHeight);
            }
        }

        // ---- Geometry ----

        internal void RecordSummary(bool diagram, Rect rect)
        {
            if (diagram)
                diagramRect = GuiSpace.ToScreen(rect);
            else
            {
                bonusesRect = GuiSpace.ToScreen(rect);
                rect.yMin += StatRowHeight;
                RecordList(SummaryRegion, rect);
            }
        }

        /// <summary>Brings the focused preset button into the strip, which scrolls once custom presets overflow it.</summary>
        internal void RecordPresetStrip(Rect rect)
        {
            int row = Model.RegionIndex == PresetsRegion ? CursorRow() : -1;
            if (row == scrolledPreset)
                return;
            scrolledPreset = row;
            if (row < 0 || row >= presets.Count || presets[row].Adjust != null)
                return;
            // MeasurePresetChipsWidth's metrics.
            GameFont font = Text.Font;
            Text.Font = GameFont.Tiny;
            float left = 4f;
            float width = 0f;
            for (int i = 0; i <= row; i++)
            {
                left += i > 0 ? width + 6f : 0f;
                width = Mathf.Max(Text.CalcSize(presets[i].Description().Label).x + 16f, i == 0 ? 68f : 80f);
            }
            Text.Font = font;
            var scroll = Main.Get<Vector2>(window, "_presetRowScroll");
            scroll.x = Mathf.Min(Mathf.Max(scroll.x, left + width - rect.width), left);
            // MUTATION-C: mirrors Widgets.BeginScrollView's ref write to _presetRowScroll; view state only.
            Main.Set(window, "_presetRowScroll", scroll);
        }

        /// <summary>Both gear regions share the window's one scroll list.</summary>
        internal void RecordRows(Rect listRect)
        {
            RecordList(GearRegion, listRect);
            RecordList(OnMapRegion, listRect);
        }

        protected internal override Rect FocusedContentRect()
        {
            if (Model.RegionIndex != SummaryRegion)
                return base.FocusedContentRect();
            int index = CursorRow();
            if (index < 0 || index >= summary.Count)
                return default(Rect);
            SummaryRow row = summary[index];
            if (row.Box.width > 0f)
                return new Rect(diagramRect.center.x + row.Box.x, diagramRect.y + row.Box.y, row.Box.width, row.Box.height);
            if (row.Column < 0)
                return new Rect(bonusesRect.x + 210f, bonusesRect.y, bonusesRect.width - 214f, 18f);
            Rect line = base.FocusedContentRect();
            float columnWidth = (line.width - 20f) / 3f;
            return new Rect(line.x + row.Column * (columnWidth + 10f), line.y, columnWidth, line.height);
        }

        protected override void RowSpan(int region, int row, out float top, out float height)
        {
            if (PanelFor(region) != null)
            {
                TreeRowSpan(buffs, row, SectionHeight, RowHeight, out top, out height);
                return;
            }
            if (region == SummaryRegion)
            {
                top = summary[row].Top;
                height = StatRowHeight;
                return;
            }
            List<GearRow> rows = RowsOf(region);
            top = row < rows.Count ? rows[row].Top : 0f;
            height = RowHeight;
        }

        protected override Vector2 Scroll(int region)
        {
            return Main.Get<Vector2>(window, ScrollField(region));
        }

        protected override void SetScroll(int region, Vector2 value)
        {
            // MUTATION-C: mirrors Widgets.BeginScrollView's ref write to scrollPos or _summaryScroll; view state only.
            Main.Set(window, ScrollField(region), value);
        }

        private static string ScrollField(int region)
        {
            return region == SummaryRegion ? "_summaryScroll" : "scrollPos";
        }
    }
}
