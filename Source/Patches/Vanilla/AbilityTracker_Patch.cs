using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System;

using RimWorld.Planet;
using RimWorld;
using Verse;

using Mastery.Core.Data.Level_Framework.Extensions;
using Mastery.Core.Data.Level_Framework.Comps;

using Mastery.Ability.Settings;
using Mastery.Ability.Data;

namespace Mastery.Ability.Patches.Vanilla
{
    public static class AbilityTracker_GainAbility
    {
        public static bool Prefix(Pawn_AbilityTracker __instance, AbilityDef def)
        {
            RimWorld.Ability ability = __instance.abilities.FirstOrDefault((RimWorld.Ability x) => x.def.defName == def.defName);

            if (__instance.abilities.Any((RimWorld.Ability x) => x.def.defName == def.defName) == false)
            {
                __instance.abilities.Add(AbilityUtility.MakeAbility(def, __instance.pawn));
            }

            __instance.Notify_TemporaryAbilitiesChanged();

            return false; //Skipping Original Method.
        }
    }

    public static class AbilityTracker_RemoveAbility
    {
        public static bool Prefix(Pawn_AbilityTracker __instance, AbilityDef def)
        {
            RimWorld.Ability ability = __instance.abilities.FirstOrDefault((RimWorld.Ability x) => x.def.defName == def.defName);

            if (ability != null)
            {
                __instance.abilities.Remove(ability);
            }

            __instance.Notify_TemporaryAbilitiesChanged();

            return false; //Skipping Original Method.
        }
    }

    public static class AbilityTracker_GetAbility
    {
        public static void Postfix(Pawn_AbilityTracker __instance, ref RimWorld.Ability __result, AbilityDef def, bool includeTemporary = false)
        {
            if (__result != null) return;

            List<RimWorld.Ability> list = (includeTemporary ? __instance.AllAbilitiesForReading : __instance.abilities);

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].def.defName == def.defName)
                {
                    __result = list[i];

                    break;
                }
            }
        }
    }

    public static class Ability_Initialize
    {
        public static void Postfix(RimWorld.Ability __instance)
        {
            if (__instance.def == null) return;

            if (!Abilities_Settings.Instance.ActiveOnThing(__instance.pawn, __instance.def.defName, out Ability_Mastery_Comp comp)) return; //Is Mastery Disabled?

            Type abilityDefType = __instance.def.GetType();

            AbilityDef runtimeDef = (AbilityDef)Activator.CreateInstance(abilityDefType);

            foreach (var fieldInfo in abilityDefType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                fieldInfo.SetValue(runtimeDef, fieldInfo.GetValue(__instance.def));
            }

            runtimeDef.cooldownTicksRange = new IntRange(
                __instance.def.cooldownTicksRange.min,
                __instance.def.cooldownTicksRange.max);

            runtimeDef.verbProperties = new VerbProperties();

            foreach (var verbFieldInfo in typeof(VerbProperties).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                verbFieldInfo.SetValue(runtimeDef.verbProperties, verbFieldInfo.GetValue(__instance.def.verbProperties));
            }

            runtimeDef.statBases = __instance.def.statBases?
                .Select(s => new StatModifier
                {
                    stat = s.stat,
                    value = s.value
                }).ToList();

            AbilityCompProperties CloneComp(AbilityCompProperties source)
            {
                Type sourceType = source.GetType();

                var runetimeComp = (AbilityCompProperties)Activator.CreateInstance(sourceType);

                foreach (var compFieldInfo in sourceType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    compFieldInfo.SetValue(runetimeComp, compFieldInfo.GetValue(source));
                }

                return runetimeComp;
            }

            runtimeDef.comps = __instance.def.comps?.Select(CloneComp).ToList();

            __instance.def = runtimeDef;

            AbilityCacheManager.AllocateStats(comp, __instance.def);
        }
    }

    public static class Ability_ExpGain
    {
        public static void Postfix(Ability_Mastery_Comp __instance, ref bool __result, Def def, Level_Action_Extension action)
        {
            if (__result != true) return; //Has It Not Leveled Up?

            if (def is AbilityDef abilityDef)
            {
                typeof(AbilityDef).GetField("cachedTooltip", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(abilityDef, null); //Clears away the cachedTooltip so that the new stats can be shown.

                AbilityCacheManager.AllocateStats(__instance, abilityDef);
            }
        }
    }

    public static class Ability_Description
    {
        public static void Postfix(AbilityDef __instance, ref string __result, Pawn pawn)
        {
            if (!Abilities_Settings.Instance.ActiveOnThing(pawn, __instance.defName, out Ability_Mastery_Comp comp)) return; //Is Mastery Disabled?

            var ability = comp.GetOrAdd(__instance.defName);

            var title = __instance.LabelCap.Colorize(ColoredText.TipSectionTitleColor);

            __result = __result.Replace(title, title + " - " + Abilities_Settings.Instance.GetConfig(__instance.defName).MasteryCalculated(ability.level, ability.exp));
        }
    }

    public static class Ability_ActivateLocal
    {
        public static void Postfix(RimWorld.Ability __instance, LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!Abilities_Settings.Instance.ActiveConfig(__instance.def.defName)) return; //Is This Ignored?

            if (__instance.pawn.HasComp<Level_Comp_Manager>())
            {
                __instance.pawn.GetComp<Level_Comp_Manager>().ActionEvent("Ability", __instance.def);
            }
        }
    }

    public static class Ability_ActivateGlobal
    {
        public static void Postfix(RimWorld.Ability __instance, GlobalTargetInfo target)
        {
            if (!Abilities_Settings.Instance.ActiveConfig(__instance.def.defName)) return; //Is This Ignored?

            if (__instance.pawn.HasComp<Level_Comp_Manager>())
            {
                __instance.pawn.GetComp<Level_Comp_Manager>().ActionEvent("Ability", __instance.def);
            }
        }
    }
}