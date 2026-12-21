using System;
using System.Reflection;
using RimWorld;
using Verse;

namespace RimWorldAccess
{
    /// <summary>
    /// Personality Plus draws its personality button beside the name on the character card. The
    /// Character tab gets it as a row right after the name, opening the same window the button
    /// opens. The window itself is plain Widgets, read by the generic reader.
    /// </summary>
    internal static class PersonalityPlusCharacterRow
    {
        private static ConstructorInfo windowCtor;
        private static Type compType;
        private static FieldInfo personalityField;
        private static PropertyInfo labelCapProperty;

        public static void Register()
        {
            var surface = new ReflectionSurface("Personality Plus character row");
            Type windowType = surface.Type("PersonalityPlus.Windows.PersonalityWindow");
            windowCtor = surface.Constructor(windowType, new[] { typeof(Pawn) });
            compType = surface.Type("PersonalityPlus.PawnComps.CompPersonality");
            personalityField = surface.Field(compType, "Personality");
            labelCapProperty = surface.Property(surface.Type("PersonalityPlus.Data.PersonalityDef"), "LabelCap");
            if (!surface.Ready)
                return;

            InspectNodeRegistry.RegisterCategoryExtender("Character", AddRow);
        }

        private static void AddRow(InspectionTreeItem categoryItem, object obj)
        {
            Pawn pawn = InspectionTreeBuilder.GetPawnFromThing(obj);
            if (pawn == null)
                return;

            InspectionTreeItem row = InspectNodeFactory.ActionRow(categoryItem, RowLabel(pawn), pawn, () => OpenWindow(pawn));
            if (categoryItem.Children.Count > 1)
            {
                categoryItem.Children.Remove(row);
                categoryItem.Children.Insert(1, row);
            }
        }

        /// <summary>The button's own label source: the personality's LabelCap, or no name before one is assigned.</summary>
        private static string RowLabel(Pawn pawn)
        {
            ThingComp comp = pawn.AllComps?.Find(c => compType.IsInstanceOfType(c));
            object personality = comp != null ? personalityField.GetValue(comp) : null;
            string name = personality != null ? labelCapProperty.GetValue(personality) as string : null;
            return string.IsNullOrEmpty(name)
                ? "RimWorldAccess.Compat.PersonalityPlus.CharacterRowUnassigned".Translate().ToString()
                : "RimWorldAccess.Compat.PersonalityPlus.CharacterRow".Translate(name).ToString();
        }

        /// <summary>Vehicle A: the button's own handler, <c>Find.WindowStack.Add(new PersonalityWindow(pawn))</c>.</summary>
        private static void OpenWindow(Pawn pawn)
        {
            try
            {
                Find.WindowStack.Add((Window)windowCtor.Invoke(new object[] { pawn }));
            }
            catch (Exception ex)
            {
                ModLogger.LimitedError("Personality Plus window", ex);
            }
        }
    }
}
