using System.Collections.Generic;
using Game.Combat.Abilities;
using Game.Combat.Abilities.Effects;
using Game.Combat.Domain;
using Game.Data.Hero;
using Game.Gameplay.Entities;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Combat
{
    public static partial class CombatContentBuilder
    {
        private const string AbilityFolder = SoRoot + "/Abilities";
        private const string KitFolder = AbilityFolder + "/Heroes";
        private const string HeroPrefabFormat = "Assets/_Project/03_Prefabs/Hero/Hero_{0}_000.prefab";
        private const string CombatPrefabFolder = "Assets/_Project/03_Prefabs/Combat";

        private const string SkillTrigger1 = "Skill_0";
        private const string SkillTrigger2 = "Skill_1";

        private sealed class AbilitySpec
        {
            public string Folder = KitFolder;
            public string AssetName;
            public string DisplayName;
            public string Description;
            public AbilityType Type = AbilityType.ElementalSkill;
            public GameElement Element;
            public float Cooldown;
            public float EnergyCost;
            public float Range = 8f;
            public float Radius = 2f;
            public float CastDuration = 0.6f;
            public float AnimationSpeed = 1f;
            public bool LocksMovement = true;
            public SkillIndicatorType Indicator = SkillIndicatorType.AreaTarget;
            public string Trigger = SkillTrigger1;
            public string CastVfx;
            public string CastVfxPoint = "";
            public float CastVfxScale = 1f;
            public List<IAbilityEffect> CastEffects = new List<IAbilityEffect>();
            public List<IAbilityEffect> Effects;
        }

        private static AbilitySO CreateAbility(AbilitySpec spec)
        {
            var ability = GetOrCreate<AbilitySO>($"{spec.Folder}/{spec.AssetName}.asset");

            ability.AbilityID = spec.AssetName;
            ability.AbilityName = spec.DisplayName;
            ability.Description = spec.Description;
            ability.Type = spec.Type;
            ability.Element = spec.Element;
            ability.Cooldown = spec.Cooldown;
            ability.EnergyCost = spec.EnergyCost;
            ability.Range = spec.Range;
            ability.IndicatorRadius = spec.Radius;
            ability.IndicatorType = spec.Indicator;
            ability.TotalCastDuration = spec.CastDuration;
            ability.LocksMovement = spec.LocksMovement;
            ability.AnimationTriggerName = spec.Trigger;
            ability.AnimationSpeed = spec.AnimationSpeed;
            ability.CastVfxPrefab = string.IsNullOrEmpty(spec.CastVfx) ? null : LoadVfx(spec.CastVfx);
            ability.CastVfxAttachPoint = spec.CastVfxPoint;
            ability.CastVfxScale = spec.CastVfxScale;
            ability.CastVfxLifetime = 0f;
            ability.CastEffects = spec.CastEffects;
            ability.Effects = spec.Effects;

            EditorUtility.SetDirty(ability);
            return ability;
        }

        private static IAbilityEffect Damage(float baseDamage, float attackMultiplier)
        {
            return new DamageEffect { BaseDamage = baseDamage, AtkMultiplier = attackMultiplier };
        }

        private static IAbilityEffect Status(StatusDefinitionSO status)
        {
            return new ApplyStatusEffect { Status = status };
        }

        private static IAbilityEffect Knockback(float distance)
        {
            return new DisplacementEffect { Type = DisplacementType.Knockback, Distance = distance };
        }

        private static IAbilityEffect Knockup(float height)
        {
            return new DisplacementEffect { Type = DisplacementType.Knockup, Distance = height, Duration = 0.6f };
        }

        private static IAbilityEffect Vfx(string prefabName, EffectOrigin origin, float scale, float lifetime)
        {
            return new VfxCueEffect { Prefab = LoadVfx(prefabName), Origin = origin, Scale = scale, Lifetime = lifetime };
        }

        private static IAbilityEffect Delayed(float delay, params IAbilityEffect[] effects)
        {
            return new DelayedEffect { Delay = delay, Effects = new List<IAbilityEffect>(effects) };
        }

        private static IAbilityEffect Area(EffectOrigin origin, float radius, params IAbilityEffect[] hitEffects)
        {
            return Area(origin, radius, 360f, hitEffects);
        }

        private static IAbilityEffect Area(EffectOrigin origin, float radius, float arcAngle, params IAbilityEffect[] hitEffects)
        {
            return new AreaEffect
            {
                Origin = origin,
                Radius = radius,
                ArcAngle = arcAngle,
                HitEffects = new List<IAbilityEffect>(hitEffects)
            };
        }

        private static IAbilityEffect AllyArea(float radius, params IAbilityEffect[] hitEffects)
        {
            return new AreaEffect
            {
                Origin = EffectOrigin.Caster,
                Team = TargetTeam.Allies,
                Radius = radius,
                HitEffects = new List<IAbilityEffect>(hitEffects)
            };
        }

        /// <summary>Gán bộ skill theo thứ tự AbilitySlot: hai chiêu, riêng Kim thêm phần tử thứ ba là biến hình.</summary>
        private static void AssignKit(string heroName, params AbilitySO[] kit)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(string.Format(HeroPrefabFormat, heroName)))
            {
                var hero = new SerializedObject(scope.prefabContentsRoot.GetComponent<HeroInstance>());
                AssignList(hero.FindProperty("abilities"), kit);
                hero.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static ZoneDamageInstance LoadZonePrefab() =>
            AssetDatabase.LoadAssetAtPath<ZoneDamageInstance>($"{CombatPrefabFolder}/Zone_Generic.prefab");
    }
}
