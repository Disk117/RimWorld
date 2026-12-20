using System.Reflection;
using Verse;

[assembly: AssemblyTitle("Corpse Implant Filter")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace CorpseImplantFilter
{
    // RimWorld evaluates Matches only for unchecked filters. Use current health
    // data so removing a part is reflected on the next query without a cache.
    public abstract class ImplantFilter : SpecialThingFilterWorker
    {
        private readonly bool withImplants;
        protected ImplantFilter(bool withImplants) { this.withImplants = withImplants; }

        public override bool CanEverMatch(ThingDef def) => def != null && def.IsCorpse;

        public override bool Matches(Thing thing)
        {
            if (!(thing is Corpse corpse)) return false;
            var conditions = corpse.InnerPawn?.health?.hediffSet?.hediffs;
            if (conditions == null) return false;

            for (int i = 0; i < conditions.Count; i++)
            {
                var condition = conditions[i];
                var def = condition?.def;
                // A removable item is required. Ordinary organs are BodyPartDefs.
                var item = def?.spawnThingOnRemoved;
                if (item == null) continue;
                if (def.countsAsAddedPartOrImplant || condition is Hediff_AddedPart ||
                    condition is Hediff_Implant || (!def.isBad && item.isTechHediff))
                    return withImplants;
            }
            return !withImplants;
        }
    }

    public sealed class WithImplants : ImplantFilter
    {
        public WithImplants() : base(true) { }
    }

    public sealed class WithoutImplants : ImplantFilter
    {
        public WithoutImplants() : base(false) { }
    }

    // The game resolves inherited ingredients before startup and copies the
    // default filter into each NEW bill. Leave saved bills and storage alone.
    [StaticConstructorOnStartup]
    internal static class BillDefaults
    {
        static BillDefaults()
        {
            var with = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail("CIF_WithImplants");
            var without = DefDatabase<SpecialThingFilterDef>.GetNamedSilentFail("CIF_WithoutImplants");
            if (with == null || without == null) return;
            foreach (var recipe in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                if (!ConsumesSelectableCorpse(recipe)) continue;
                var original = recipe.defaultIngredientFilter;
                if (original == null || !original.Allows(with) || !original.Allows(without) ||
                    recipe.forceHiddenSpecialFilters?.Contains(with) == true) continue;

                // A mod can share a filter between recipes or with a fixed filter.
                // Copy it so the player can still opt in on the individual bill.
                var defaults = new ThingFilter();
                defaults.CopyAllowancesFrom(original);
                defaults.SetAllow(with, false);
                recipe.defaultIngredientFilter = defaults;
            }
        }

        private static bool ConsumesSelectableCorpse(RecipeDef recipe)
        {
            // Resurrection and implant retrieval need their original inputs.
            if (recipe?.ingredients == null || recipe.fixedIngredientFilter == null ||
                recipe.mechResurrection || recipe.defName == "NecroRipper_ExtractImplants") return false;

            foreach (var ingredient in recipe.ingredients)
            {
                var pool = ingredient?.filter;
                // A single fixed ingredient bypasses RimWorld's editable bill filter.
                if (pool == null || pool.AllowedDefCount <= 1) continue;
                foreach (var def in pool.AllowedThingDefs)
                    if (def != null && def.IsCorpse && recipe.fixedIngredientFilter.Allows(def))
                        return true;
            }
            return false;
        }
    }
}
