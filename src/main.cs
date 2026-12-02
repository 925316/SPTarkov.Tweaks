using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using System.Text.Json.Nodes;
using DamageEffectType = SPTarkov.Server.Core.Models.Enums.DamageEffectType;

namespace Speedloader;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.sp.bela.speedloader";
    public string Name { get; init; } = "Speedloader";
    public string Author { get; init; } = "Bela";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("1.3.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "https://github.com/925316/SPTarkov.Tweaks";
    public string License { get; init; } = "AGPL-3.0";
    public bool HasPrepatcher { get; init; } = false;
}

[Injectable(TypePriority = int.MaxValue - 1000)]
public class Main(
    ISptLogger<Main> logger,
    ModHelper modHelper,
    GlobalTable globalTable,
    LocationTable locationTable,
    TemplateTable templateTable,
    HideoutTable hideoutTable,
    HideoutConfig hideoutConfig
    )
    : IOnLoad
{
    private static readonly MongoId m_ammoParentId = "5485a8684bdc2da71d8b4567";
    private static readonly MongoId m_purseItemId = "5732ee6a24597719ae0c0281";
    private static readonly MongoId m_propitalItemId = "5c0e530286f7747fa1419862";

    private const string m_propitalBuffName = "BuffsPropital";
    private const string m_defaultExplosiveBulletId = "5fc382b6d6fa9c00c571bbc3"; // .338 TAC-X

    // GP coin shares the Money node but is not currency, so it is deliberately absent.
    private static readonly MongoId[] m_currencyItemIds =
    [
        "5449016a4bdc2d6f028b456f", // Rubles
        "5696686a4bdc2da3298b456a", // Dollars
        "569668774bdc2da2298b4568", // Euro
    ];

    private JsonObject? config;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        config = null;

        try
        {
            config = modHelper.GetJsonDataFromModFile<JsonObject>("db", "config.json");
        }
        catch (Exception ex)
        {
            logger.Warning($"[Speedloader]: db/config.json not loaded, using defaults. Error: {ex.Message}");
        }

        var globals = globalTable.Configuration; // globals.json
        var items = templateTable.Items;

        var applied = new List<string>(8);

        try
        {
            ApplyTweaks(globals, items, applied);
        }
        catch (Exception ex)
        {
            logger.Error("[Speedloader]: aborted while applying tweaks, tables may be partially modified.", ex);
        }

        if (applied.Count > 0)
        {
            logger.Info($"[Speedloader]: {string.Join(", ", applied)}");
        }

        return Task.CompletedTask;
    }

    private void ApplyTweaks(GlobalConfig globals, Dictionary<MongoId, TemplateItem> items, List<string> applied)
    {
        if (GetConfig("GrowthTweaks", "Enabled", false))
        {
            var mult = GetConfig("GrowthTweaks", "Multiplier", 2.5);

            // Skill progress rates
            globals.SkillsSettings.WeaponSkillProgressRate *= mult;
            globals.SkillsSettings.SkillProgressRate *= mult;

            // Experience gains
            var exp = globals.Exp;
            exp.Heal.ExperienceForHeal = Math.Round(exp.Heal.ExperienceForHeal * mult);
            exp.Heal.ExperienceForEnergy = Math.Round(exp.Heal.ExperienceForEnergy * mult);
            exp.Heal.ExperienceForHydration = Math.Round(exp.Heal.ExperienceForHydration * mult);

            exp.Kill.VictimLevelExperience = Math.Round(exp.Kill.VictimLevelExperience * mult);
            exp.Kill.VictimBotLevelExperience = Math.Round(exp.Kill.VictimBotLevelExperience * mult);
            exp.Kill.BotExpOnDamageAllHealth = Math.Round(exp.Kill.BotExpOnDamageAllHealth * mult);
            exp.Kill.PmcExpOnDamageAllHealth = Math.Round(exp.Kill.PmcExpOnDamageAllHealth * mult);
            exp.Kill.BotHeadShotMultiplier *= mult;
            exp.Kill.PmcHeadShotMultiplier *= mult;

            exp.MatchEnd.SurvivedMultiplier *= mult;
            exp.MatchEnd.MiaMultiplier *= mult;
            exp.MatchEnd.RunnerMultiplier *= mult;
            exp.MatchEnd.LeftMultiplier *= mult;
            exp.MatchEnd.KilledMultiplier *= mult;
            exp.MatchEnd.SurvivedExpReward = Math.Round(exp.MatchEnd.SurvivedExpReward * mult);
            exp.MatchEnd.MiaExpReward = Math.Round(exp.MatchEnd.MiaExpReward * mult);
            exp.MatchEnd.RunnerExpReward = Math.Round(exp.MatchEnd.RunnerExpReward * mult);
            exp.MatchEnd.TransitExpReward = Math.Round(exp.MatchEnd.TransitExpReward * mult);

            exp.TriggerMult = Math.Round(exp.TriggerMult * mult);
            exp.ExperienceForLevelOneDogtag *= mult;
            exp.ExperienceForLockedDoorOpen = Math.Round(exp.ExperienceForLockedDoorOpen * mult);
            exp.ExperienceForLockedDoorBreach = Math.Round(exp.ExperienceForLockedDoorBreach * mult);

            foreach (var lootAttempt in exp.LootAttempts)
            {
                lootAttempt.KExp *= mult;
            }

            applied.Add($"Growth x{mult}");
        }

        if (GetConfig("AmmoTweaks", "Enabled", true))
        {
            var loadTime = GetConfig("AmmoTweaks", "BaseLoadTime", 0.05);
            var unloadTime = GetConfig("AmmoTweaks", "BaseUnLoadTime", 0.05);
            var stackMult = GetConfig("AmmoTweaks", "AmmoStackMultiplier", 6);

            globals.BaseLoadTime = loadTime;
            globals.BaseUnloadTime = unloadTime;

            if (stackMult > 1)
            {
                foreach (var item in items.Values)
                {
                    if (item.Parent == m_ammoParentId)
                    {
                        item.Properties.StackMaxSize = (int)Math.Min(int.MaxValue, (long)item.Properties.StackMaxSize * stackMult);
                    }
                }
            }

            applied.Add($"Ammo(load {loadTime}s, stack x{stackMult})");
        }

        if (GetConfig("RaidTweaks", "Enabled", true))
        {
            var raidMinutes = Math.Max(1, GetConfig("RaidTweaks", "RaidTimeMinutes", 120));

            foreach (var location in locationTable.GetDictionary().Values)
            {
                var raidBase = location?.Base;

                if (raidBase is null)
                {
                    continue;
                }

                // exit_access_time is deliberately not written: unused by the 0.16.9.5 client, not re-checked on 1.3.5
                raidBase.EscapeTimeLimit = raidMinutes;
                raidBase.EscapeTimeLimitCoop = raidMinutes;
                raidBase.EscapeTimeLimitPVE = raidMinutes;
            }

            applied.Add($"Raid {raidMinutes}min");
        }

        if (GetConfig("SecuredContainerTweaks", "Enabled", false))
        {
            var containerWeightKg = GetConfig("SecuredContainerTweaks", "WeightKg", -100.0);
            var containerCount = 0;

            foreach (var (id, container) in items)
            {
                if (container.Properties.IsSecured == true && id != m_purseItemId)
                {
                    container.Properties.Weight = containerWeightKg;
                    containerCount++;
                }
            }

            applied.Add($"Secure containers {containerCount}x {containerWeightKg}kg");
        }

        if (GetConfig("MoneyTweaks", "Enabled", false))
        {
            var maxLobby = GetConfig("MoneyTweaks", "MaxInLobby", 1000000);
            var stackMult = GetConfig("MoneyTweaks", "StackMultiplier", 1);

            if (maxLobby <= 0)
            {
                logger.Warning($"[Speedloader]: MoneyTweaks.MaxInLobby is {maxLobby}, skipped.");
            }
            else
            {
                var currencies = m_currencyItemIds.AsSpan();
                var matched = 0;

                foreach (var restriction in globals.RestrictionsInRaid)
                {
                    if (!currencies.Contains(restriction.TemplateId))
                    {
                        continue;
                    }

                    restriction.MaxInLobby = maxLobby;

                    if (restriction.MaxInRaid < maxLobby)
                    {
                        restriction.MaxInRaid = maxLobby;
                    }

                    matched++;
                }

                if (stackMult > 1)
                {
                    foreach (var currencyId in currencies)
                    {
                        if (items.TryGetValue(currencyId, out var currency))
                        {
                            currency.Properties.StackMaxSize = (int)Math.Min(int.MaxValue, (long)currency.Properties.StackMaxSize * stackMult);
                        }
                    }
                }

                applied.Add($"Money(carry {maxLobby}, {matched} currencies, stack x{stackMult})");
            }
        }

        if (GetConfig("HideoutTweaks", "Enabled", false))
        {
            var operationSeconds = GetConfig("HideoutTweaks", "OperationTimeSeconds", 3);

            if (operationSeconds > 0)
            {
                var capped = CapHideoutTimes(hideoutTable, hideoutConfig, operationSeconds);
                applied.Add($"Hideout ops {operationSeconds}s (capped {capped})");
            }
        }

        if (GetConfig("PropitalTweaks", "Enabled", false) && items.TryGetValue(m_propitalItemId, out var propital))
        {
            var uses = Math.Max(1, GetConfig("PropitalTweaks", "Uses", 9));
            var effectSeconds = Math.Max(30d, GetConfig("PropitalTweaks", "EffectSeconds", 300d));
            var tailDelay = Math.Max(0d, effectSeconds - 30d);

            var propitalProperties = propital.Properties;

            // Charges: a zero hpResourceRate makes each use cost exactly one charge instead of hp
            propitalProperties.MaxHpResource = uses;
            propitalProperties.HpResourceRate = 0;

            // Cost 0 keeps every use at one charge; a non-zero cost is deducted per effect
            propitalProperties.EffectsDamage ??= new Dictionary<DamageEffectType, EffectsDamageProperties>();
            propitalProperties.EffectsDamage[DamageEffectType.LightBleeding] = new EffectsDamageProperties { Cost = 0, Delay = 0, Duration = 0, FadeOut = 0 };
            propitalProperties.EffectsDamage[DamageEffectType.HeavyBleeding] = new EffectsDamageProperties { Cost = 0, Delay = 0, Duration = 0, FadeOut = 0 };
            propitalProperties.EffectsDamage[DamageEffectType.Fracture] = new EffectsDamageProperties { Cost = 0, Delay = 0, Duration = 0, FadeOut = 0 };
            propitalProperties.EffectsDamage[DamageEffectType.Contusion] = new EffectsDamageProperties { Cost = 0, Delay = 0, Duration = effectSeconds, FadeOut = 0 };
            propitalProperties.EffectsDamage[DamageEffectType.Pain] = new EffectsDamageProperties { Cost = 0, Delay = 0, Duration = effectSeconds, FadeOut = 5 };

            // BuffType strings must match the client's EStimulatorBuffType names
            globals.Health.Effects.Stimulator.Buffs[m_propitalBuffName] =
            [
                CreateBuff("HealthRate", effectSeconds, 1, delay: 1),
                CreateBuff("SkillRate", effectSeconds, 20, "Metabolism", 1),
                CreateBuff("SkillRate", effectSeconds, 20, "Health", 1),
                CreateBuff("SkillRate", effectSeconds, 20, "Vitality", 1),
                CreateBuff("HandsTremor", 30, delay: tailDelay),
                CreateBuff("QuantumTunnelling", 30, delay: tailDelay),
                CreateBuff("RemoveAllBloodLosses", effectSeconds),
                CreateBuff("RemoveNegativeEffects", effectSeconds),
            ];

            applied.Add($"Propital {uses} uses + all-cure {effectSeconds}s");
        }

        if (GetConfig("ExplosiveBulletTweaks", "Enabled", false))
        {
            var bulletId = GetConfig("ExplosiveBulletTweaks", "BulletId", m_defaultExplosiveBulletId);

            if (!bulletId.TryParseMongoId(out var bulletMongoId))
            {
                logger.Warning($"[Speedloader]: ExplosiveBulletTweaks.BulletId '{bulletId}' is not a valid 24-char item id, skipped.");
            }
            else if (!items.TryGetValue(bulletMongoId, out var explosiveBullet))
            {
                logger.Warning($"[Speedloader]: ExplosiveBulletTweaks.BulletId '{bulletId}' has no item template, skipped.");
            }
            else if (explosiveBullet.Parent != m_ammoParentId)
            {
                logger.Warning($"[Speedloader]: ExplosiveBulletTweaks.BulletId '{bulletId}' is not an ammo item, skipped.");
            }
            else
            {
                var bulletProperties = explosiveBullet.Properties;

                bulletProperties.HasGrenaderComponent = true;
                bulletProperties.ExplosionStrength = 120;
                bulletProperties.ExplosionType = "smallgrenade_expl";
                bulletProperties.FuzeArmTimeSec = 0.005;
                bulletProperties.MinExplosionDistance = 2;
                bulletProperties.MaxExplosionDistance = 5;
                bulletProperties.Contusion = new Vector3(1.5f, 6f, 9f);
                bulletProperties.FragmentsCount = 30;
                bulletProperties.ShowHitEffectOnExplode = false;
                applied.Add($"Explosive {explosiveBullet.Name ?? bulletId}");
            }
        }
    }

    private static int CapHideoutTimes(HideoutTable hideoutTable, HideoutConfig hideoutConfig, int cap)
    {
        var capped = 0;

        foreach (var area in hideoutTable.Areas)
        {
            capped += CapArea(area, cap);
        }

        if (hideoutTable.CustomAreas is { } customAreas)
        {
            foreach (var area in customAreas)
            {
                capped += CapArea(area, cap);
            }
        }

        var production = hideoutTable.Production;

        foreach (var recipe in production.Recipes)
        {
            if (recipe.ProductionTime > cap)
            {
                recipe.ProductionTime = cap;
                capped++;
            }
        }

        foreach (var scavRecipe in production.ScavRecipes)
        {
            if (scavRecipe.ProductionTime > cap)
            {
                scavRecipe.ProductionTime = cap;
                capped++;
            }
        }

        var cultistCircle = hideoutConfig.CultistCircle;

        // -1 means "no override, use craftTimeThresholds"; only replace an absent or larger override
        if (cultistCircle.CraftTimeOverride < 0 || cultistCircle.CraftTimeOverride > cap)
        {
            cultistCircle.CraftTimeOverride = cap;
            capped++;
        }

        foreach (var directReward in cultistCircle.DirectRewards)
        {
            if (directReward.CraftTimeSeconds > cap)
            {
                directReward.CraftTimeSeconds = cap;
                capped++;
            }
        }

        return capped;
    }

    private static int CapArea(HideoutArea area, int cap)
    {
        if (area.Stages is null)
        {
            return 0;
        }

        var capped = 0;

        foreach (var stage in area.Stages.Values)
        {
            if (stage.ConstructionTime > cap)
            {
                stage.ConstructionTime = cap;
                capped++;
            }

            foreach (var improvement in stage.Improvements)
            {
                if (improvement.ImprovementTime > cap)
                {
                    improvement.ImprovementTime = cap;
                    capped++;
                }
            }
        }

        return capped;
    }

    private T GetConfig<T>(string section, string key, T fallback) where T : struct
    {
        if (config is null || config[section] is not JsonObject sectionObject || sectionObject[key] is not JsonValue value)
        {
            return fallback;
        }

        if (value.TryGetValue(out T result))
        {
            return result;
        }

        // JsonValue will not read 120.0 as int, which users do write
        if (typeof(T) == typeof(int) && value.TryGetValue(out double number) && number % 1 == 0
            && number is >= int.MinValue and <= int.MaxValue)
        {
            return (T)(object)(int)number;
        }

        return fallback;
    }

    private string GetConfig(string section, string key, string fallback)
    {
        if (config is null || config[section] is not JsonObject sectionObject || sectionObject[key] is not JsonValue value
            || !value.TryGetValue(out string? result) || string.IsNullOrWhiteSpace(result))
        {
            return fallback;
        }

        return result;
    }

    private static StimulatorBuff CreateBuff(string buffType, double duration, double value = 0, string skillName = "", double delay = 0)
    {
        return new StimulatorBuff
        {
            BuffType = buffType,
            Chance = 1,
            Delay = delay,
            Duration = duration,
            Value = value,
            AbsoluteValue = true,
            SkillName = skillName,
        };
    }
}
