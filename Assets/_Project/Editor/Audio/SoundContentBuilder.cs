using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Game.Combat.Abilities;
using Game.Combat.Abilities.BasicAttack;
using Game.Combat.Abilities.Effects;
using Game.Combat.Domain;
using Game.Combat.Feedback;
using Game.Data.Hero;
using Game.Monster;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Audio
{
    /// <summary>
    /// Nạp clip trong 05_Sounds vào CombatSoundBank và điền key vào skill, trạng thái, quái.
    /// Tên file là key, đuôi _01, _02 là biến thể. Chạy lại an toàn: entry đã có chỉ được cập nhật clip, giữ âm lượng đã chỉnh tay.
    /// </summary>
    public static class SoundContentBuilder
    {
        public const string SfxFolder = "Assets/_Project/05_Sounds/Sound Effect";
        public const string BgmFolder = "Assets/_Project/05_Sounds/BGM";
        private const string AmbiencePrefix = "amb_";
        private const string AbilityFolder = "Assets/_Project/Game/Features/Combat/SOs/Abilities/Heroes";
        private const string StatusFolder = "Assets/_Project/Game/Features/Combat/SOs/Status";
        private const string MonsterFolder = "Assets/_Project/03_Prefabs/Monster";

        private const float DefaultVolume = 0.6f;
        // Tiếng rít bắt đầu trước lúc thiên thạch chạm đất chừng này giây.
        private const float MeteorFallLead = 0.55f;

        private readonly struct Mix
        {
            public readonly float Volume;
            public readonly bool Is2D;
            public readonly float MinInterval;
            public readonly float PitchSpread;

            public Mix(float volume, bool is2D = false, float minInterval = 0.05f, float pitchSpread = 0.05f)
            {
                Volume = volume;
                Is2D = is2D;
                MinInterval = minInterval;
                PitchSpread = pitchSpread;
            }
        }

        // Âm không có ở đây dùng DefaultVolume, 3D.
        private static readonly Dictionary<string, Mix> MixByKey = new Dictionary<string, Mix>
        {
            { "hit_fire", new Mix(0.5f) }, { "hit_water", new Mix(0.6f) }, { "hit_wood", new Mix(0.5f) }, { "hit_earth", new Mix(0.5f) },
            { "water_shot", new Mix(0.4f) }, { "water_rain_loop", new Mix(0.6f, pitchSpread: 0f) },
            { "fire_meteor_fall", new Mix(0.45f) }, { "fire_meteor_cast", new Mix(0.5f) },
            { "ultimate_cast", new Mix(0.55f, true, 0.3f, 0f) },
            { "status_stun", new Mix(0.45f, minInterval: 0.2f) }, { "status_burn", new Mix(0.45f, minInterval: 0.2f) },
            { "status_wet", new Mix(0.45f, minInterval: 0.2f) }, { "status_root", new Mix(0.5f, minInterval: 0.2f) },
            { "status_petrify", new Mix(0.55f, minInterval: 0.2f) }, { "status_petrify_break", new Mix(0.5f, minInterval: 0.2f) },
            { "status_armor_break", new Mix(0.5f, minInterval: 0.2f) },
            { "heal", new Mix(0.4f, minInterval: 0.8f) }, { "reaction", new Mix(0.5f, minInterval: 0.2f) },
            { "shield_hit", new Mix(0.5f, minInterval: 0.08f) }, { "shield_break", new Mix(0.65f, minInterval: 0.3f) },
            { "hero_swap", new Mix(0.45f, true, 0.15f, 0.02f) }, { "lock_on", new Mix(0.45f, true, 0.1f, 0f) },
            { "ultimate_ready", new Mix(0.4f, true, 1f, 0f) }, { "skill_ready", new Mix(0.35f, true, 0.2f, 0f) },
            { "player_hurt", new Mix(0.4f, true, 0.25f) },
            { "step_grass", new Mix(0.55f, minInterval: 0.12f, pitchSpread: 0.08f) },
            { "step_stone", new Mix(0.5f, minInterval: 0.12f, pitchSpread: 0.08f) },
            { "step_wood", new Mix(0.5f, minInterval: 0.12f, pitchSpread: 0.08f) },
            { "step_titan", new Mix(0.45f, minInterval: 0.2f) }, { "jump", new Mix(0.5f, minInterval: 0.1f) },
            { "hero_death", new Mix(0.6f, minInterval: 0.2f) }, { "hero_revive", new Mix(0.55f, true, 1f, 0f) },
            { "crab_alert", new Mix(0.5f, minInterval: 0.3f) }, { "crab_attack", new Mix(0.5f, minInterval: 0.08f) },
            { "crab_hurt", new Mix(0.4f, minInterval: 0.12f) }, { "crab_death", new Mix(0.6f, minInterval: 0.1f) },
            { "crab_respawn", new Mix(0.45f, minInterval: 0.2f) },
            { "boss_roar", new Mix(0.8f, minInterval: 3f) }, { "boss_step", new Mix(0.45f, minInterval: 0.2f) },
            { "boss_death", new Mix(0.8f, minInterval: 1f) },
            { "ui_click", new Mix(0.7f, true, 0.03f, 0.02f) }, { "ui_open", new Mix(0.45f, true, 0.1f, 0f) },
            { "ui_close", new Mix(0.45f, true, 0.1f, 0f) }, { "ui_confirm", new Mix(0.55f, true, 0.1f, 0f) },
            { "ui_error", new Mix(0.4f, true, 0.25f, 0f) },
            { "gacha_roll", new Mix(0.55f, true, 0.1f, 0f) }, { "gacha_normal", new Mix(0.55f, true, 0.1f, 0f) },
            { "gacha_rare", new Mix(0.6f, true, 0.1f, 0f) },
            { "checkpoint", new Mix(0.5f, true, 1f, 0f) }, { "portal", new Mix(0.55f, true, 1f, 0f) },
        };

        [MenuItem("Tools/Audio/Build Sound Bank And Keys")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var report = new StringBuilder("[Sound] ");
            ApplyImportSettings();
            BuildBank(report);
            WireFeedbackConfig();
            WireAbilities(report);
            WireStatuses(report);
            WireMonsters(report);
            AssetDatabase.SaveAssets();
            return report.ToString();
        }

        #region Import, bank

        /// <summary>Nhạc phát thẳng từ đĩa, tiếng môi trường giữ dạng nén, để không giải nén hàng trăm MB vào RAM.</summary>
        private static void ApplyImportSettings()
        {
            foreach (string path in FindClipPaths(BgmFolder)) SetLoadType(path, AudioClipLoadType.Streaming);
            foreach (string path in FindClipPaths(SfxFolder))
            {
                if (KeyOf(path).StartsWith(AmbiencePrefix)) SetLoadType(path, AudioClipLoadType.CompressedInMemory);
            }
        }

        private static void SetLoadType(string path, AudioClipLoadType loadType)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType == loadType) return;

            settings.loadType = loadType;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static void BuildBank(StringBuilder report)
        {
            var bank = Resources.Load<CombatSoundBankSO>(CombatSoundBankSO.ResourcePath);
            int added = 0;
            int updated = 0;

            foreach (IGrouping<string, string> group in FindClipPaths(SfxFolder).GroupBy(KeyOf).OrderBy(g => g.Key))
            {
                if (group.Key.StartsWith(AmbiencePrefix)) continue;

                CombatSoundBankSO.Entry entry = bank.Find(group.Key);
                if (entry == null)
                {
                    entry = CreateEntry(group.Key);
                    bank.Entries.Add(entry);
                    added++;
                }
                else
                {
                    updated++;
                }
                entry.Clips = group.OrderBy(path => path).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToList();
            }

            EditorUtility.SetDirty(bank);
            report.AppendLine($"Bank: thêm {added}, cập nhật {updated}, tổng {bank.Entries.Count} key.");
        }

        private static CombatSoundBankSO.Entry CreateEntry(string key)
        {
            Mix mix = MixByKey.TryGetValue(key, out Mix found) ? found : new Mix(DefaultVolume);
            return new CombatSoundBankSO.Entry
            {
                Key = key,
                Volume = mix.Volume,
                Is2D = mix.Is2D,
                MinInterval = mix.MinInterval,
                PitchMin = 1f - mix.PitchSpread,
                PitchMax = 1f + mix.PitchSpread
            };
        }

        private static IEnumerable<string> FindClipPaths(string folder)
        {
            return AssetDatabase.FindAssets("t:AudioClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath);
        }

        private static string KeyOf(string path) => Regex.Replace(Path.GetFileNameWithoutExtension(path), @"_\d+$", string.Empty);

        #endregion

        #region Combat data

        private static void WireFeedbackConfig()
        {
            var config = Resources.Load<CombatFeedbackSO>(CombatFeedbackSO.ResourcePath);
            SetHitSound(config, GameElement.Fire, "hit_fire");
            SetHitSound(config, GameElement.Water, "hit_water");
            SetHitSound(config, GameElement.Wood, "hit_wood");
            SetHitSound(config, GameElement.Earth, "hit_earth");
            EditorUtility.SetDirty(config);
        }

        private static void SetHitSound(CombatFeedbackSO config, GameElement element, string key)
        {
            CombatFeedbackSO.ElementFeedback entry = config.Get(element);
            entry.HitSoundKey = key;
            entry.MuteImpactPrefabAudio = true;
        }

        private static void WireAbilities(StringBuilder report)
        {
            SetAbility("Earth_Skill1_StoneWall", report, execute: "earth_wall");
            SetAbility("Earth_Skill2_RockPillar", report, execute: "earth_pillar_charge");
            SetAbility("Earth_Ultimate_StoneGuard", report, execute: "earth_guard");
            SetAbility("Water_Skill1_AquaShield", report, execute: "water_shield");
            SetAbility("Water_Skill2_Rain", report);
            SetAbility("Water_Ultimate_Tide", report, execute: "water_tide");
            SetAbility("Wood_Skill1_Shockwave", report, execute: "wood_shockwave", muteVfx: true);
            SetAbility("Wood_Skill2_Entangle", report, execute: "wood_entangle", muteVfx: true);
            SetAbility("Wood_Ultimate_LivingForest", report, execute: "wood_forest", muteVfx: true);
            SetAbility("Fire_Skill1_FlameShot", report, cast: "fire_charge_small");
            SetAbility("Fire_Skill2_InfernoBlast", report, cast: "fire_charge_big");
            SetAbility("Fire_Ultimate_MeteorRain", report, cast: "fire_meteor_cast");

            AddPillarCue(report);
            AddRainCue(report);
            AddMeteorCues(report);

            var waterShot = AssetDatabase.LoadAssetAtPath<BasicAttackSO>($"{AbilityFolder}/Basic_Water.asset");
            waterShot.ShootSoundKey = "water_shot";
            EditorUtility.SetDirty(waterShot);
        }

        private static AbilitySO LoadAbility(string name) => AssetDatabase.LoadAssetAtPath<AbilitySO>($"{AbilityFolder}/{name}.asset");

        private static void SetAbility(string name, StringBuilder report, string cast = "", string execute = "", bool muteVfx = false)
        {
            AbilitySO ability = LoadAbility(name);
            if (ability == null)
            {
                report.AppendLine($"[LỖI] Không thấy skill {name}.");
                return;
            }

            ability.CastSoundKey = cast;
            ability.ExecuteSoundKey = execute;
            RemoveSoundCues(ability.Effects);
            if (muteVfx)
            {
                foreach (VfxCueEffect cue in ability.Effects.OfType<VfxCueEffect>()) cue.MuteBuiltInAudio = true;
            }
            EditorUtility.SetDirty(ability);
        }

        /// <summary>Gỡ các cue lần chạy trước đã thêm, kể cả DelayedEffect chỉ chứa cue.</summary>
        private static void RemoveSoundCues(List<IAbilityEffect> effects)
        {
            effects.RemoveAll(effect => effect is SoundCueEffect
                || effect is DelayedEffect delayed && delayed.Effects.Count > 0 && delayed.Effects.All(inner => inner is SoundCueEffect));
            foreach (DelayedEffect delayed in effects.OfType<DelayedEffect>()) RemoveSoundCues(delayed.Effects);
        }

        /// <summary>Cột đá bật lên đúng lúc gây sát thương, sau tiếng đất rung.</summary>
        private static void AddPillarCue(StringBuilder report)
        {
            DelayedEffect strike = LoadAbility("Earth_Skill2_RockPillar").Effects.OfType<DelayedEffect>().FirstOrDefault();
            if (strike == null) report.AppendLine("[LỖI] RockPillar không có DelayedEffect.");
            else strike.Effects.Insert(0, new SoundCueEffect { SoundKey = "earth_pillar" });
        }

        private static void AddRainCue(StringBuilder report)
        {
            AbilitySO rain = LoadAbility("Water_Skill2_Rain");
            ZoneDamageEffect zone = rain.Effects.OfType<ZoneDamageEffect>().FirstOrDefault();
            if (zone == null) report.AppendLine("[LỖI] Rain không có ZoneDamageEffect.");
            else rain.Effects.Add(new SoundCueEffect { SoundKey = "water_rain_loop", LoopDuration = zone.Duration });
        }

        private static void AddMeteorCues(StringBuilder report)
        {
            AbilitySO meteor = LoadAbility("Fire_Ultimate_MeteorRain");
            List<float> impacts = meteor.Effects.OfType<DelayedEffect>().Select(delayed => delayed.Delay).ToList();
            if (impacts.Count == 0) report.AppendLine("[LỖI] MeteorRain không có đợt nổ nào.");

            foreach (float impact in impacts)
            {
                var fall = new DelayedEffect { Delay = Mathf.Max(0f, impact - MeteorFallLead) };
                fall.Effects.Add(new SoundCueEffect { SoundKey = "fire_meteor_fall" });
                meteor.Effects.Add(fall);
            }
        }

        private static void WireStatuses(StringBuilder report)
        {
            SetStatus("Status_Stun", "status_stun", "", report);
            SetStatus("Status_Burn", "status_burn", "", report);
            SetStatus("Status_Wet", "status_wet", "", report);
            SetStatus("Status_Root", "status_root", "", report);
            SetStatus("Status_Petrify", "status_petrify", "status_petrify_break", report);
            SetStatus("Status_ArmorBreak", "status_armor_break", "", report);
        }

        private static void SetStatus(string name, string applyKey, string removeKey, StringBuilder report)
        {
            var status = AssetDatabase.LoadAssetAtPath<StatusDefinitionSO>($"{StatusFolder}/{name}.asset");
            if (status == null)
            {
                report.AppendLine($"[LỖI] Không thấy trạng thái {name}.");
                return;
            }

            status.ApplySoundKey = applyKey;
            status.RemoveSoundKey = removeKey;
            EditorUtility.SetDirty(status);
        }

        private static void WireMonsters(StringBuilder report)
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { MonsterFolder }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (!prefab.TryGetComponent(out MonsterInstance monster) || !ApplyMonsterKeys(prefab.name, monster.Sounds)) continue;

                EditorUtility.SetDirty(monster);
                PrefabUtility.SavePrefabAsset(prefab);
                count++;
            }
            report.AppendLine($"Quái: đã gắn {count} prefab.");
        }

        private static bool ApplyMonsterKeys(string prefabName, MonsterSounds sounds)
        {
            if (prefabName.StartsWith("Monster_Crab"))
            {
                sounds.AlertKey = "crab_alert";
                sounds.AttackKey = "crab_attack";
                sounds.HurtKey = "crab_hurt";
                sounds.DeathKey = "crab_death";
                sounds.RespawnKey = "crab_respawn";
                return true;
            }
            if (prefabName.StartsWith("Boss_"))
            {
                sounds.AlertKey = "boss_roar";
                sounds.AlertCooldown = 20f;
                sounds.DeathKey = "boss_death";
                // Boss_Fire bay lơ lửng nên không có bước chân.
                sounds.StepKey = prefabName == "Boss_Fire" ? "" : "boss_step";
                return true;
            }
            return false;
        }

        #endregion
    }
}
