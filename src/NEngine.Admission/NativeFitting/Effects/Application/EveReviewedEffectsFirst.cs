namespace NEngine.Admission.NativeFitting;

internal static partial class EveOrdinarySignatures
{
    // Exact semantic metadata and ordered modifier structures; documented limited faults go to T115.
    private static readonly EveReviewedEffect[] First =
    [
        new(9,
            "disallowAutoRepeat=false;effectCategoryID=2;electronicChance=false;guid=\"effects.M" +
            "issileDeployment\";isAssistance=false;isOffensive=true;isWarpSafe=false;name=\"missi" +
            "leLaunching\";propulsionChance=false;rangeChance=false",
            []),
        new(11,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"loPower\";propulsionChance=fal" +
            "se;rangeChance=false",
            []),
        new(12,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"hiPower\";propulsionChance=fal" +
            "se;rangeChance=false",
            []),
        new(16,
            "disallowAutoRepeat=false;effectCategoryID=1;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"online\";propulsionChance=fals" +
            "e;rangeChance=false",
            []),
        new(34,
            "disallowAutoRepeat=false;dischargeAttributeID=6;distribution=2;durationAttributeID" +
            "=51;effectCategoryID=2;electronicChance=false;falloffAttributeID=158;guid=\"effects" +
            ".ProjectileFired\";isAssistance=false;isOffensive=true;isWarpSafe=false;name=\"proje" +
            "ctileFired\";propulsionChance=false;rangeAttributeID=54;rangeChance=false;trackingS" +
            "peedAttributeID=160",
            []),
        new(40,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"launcherFitted\";propulsionCha" +
            "nce=false;rangeChance=false",
            []),
        new(42,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"turretFitted\";propulsionChanc" +
            "e=false;rangeChance=false",
            []),
        new(89,
            "disallowAutoRepeat=false;effectCategoryID=4;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"projectileWeaponSpeedMultiply" +
            "\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "LocationGroupModifier", 51, 204, 4, Group: 55),
            ]),
        new(92,
            "disallowAutoRepeat=false;effectCategoryID=4;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"projectileWeaponDamageMultipl" +
            "y\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "LocationGroupModifier", 64, 64, 4, Group: 55),
            ]),
        new(101,
            "disallowAutoRepeat=false;dischargeAttributeID=6;distribution=2;durationAttributeID" +
            "=51;effectCategoryID=1;electronicChance=false;guid=\"\";isAssistance=false;isOffensi" +
            "ve=false;isWarpSafe=false;name=\"useMissiles\";propulsionChance=false;rangeChance=fa" +
            "lse",
            []),
        new(132,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"skillEffect\";propulsionChance" +
            "=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 280, 276, 2),
                new("itemID", "ItemModifier", 280, 275, 9),
            ]),
        new(152,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"skillBoostDamageMultiplierBon" +
            "us\";propulsionChance=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 292, 280, 0),
            ]),
        new(163,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"rapidFiringSkillBoostRofBonus" +
            "\";propulsionChance=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 293, 280, 0),
            ]),
        new(174,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"smallProjectileTurretDamageMu" +
            "ltiplierBonusPostPercentDamageMultiplierLocationShipModulesRequiringSmallProjectil" +
            "eTurret\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "LocationRequiredSkillModifier", 64, 292, 6, Skill: 3302),
            ]),
        new(211,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"sensorUpgradesSkillBoostCpuNe" +
            "edBonus\";propulsionChance=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 310, 280, 0),
            ]),
        new(232,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"evasiveManuveringSkillBoostAg" +
            "ilityBonus\";propulsionChance=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 151, 280, 0),
            ]),
        new(253,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"shadowBarrageDmgMultiplierWit" +
            "hDamageMultiplierPostPercentBarrageDmgMutator\";propulsionChance=false;rangeChance=" +
            "false",
            [
                new("itemID", "ItemModifier", 326, 64, -1),
                new("itemID", "ItemModifier", 326, 324, 6),
            ]),
        new(254,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"shadowBarrageFalloffWithFallo" +
            "ffPostPercentBarrageFalloffMutator\";propulsionChance=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 328, 158, -1),
                new("itemID", "ItemModifier", 328, 325, 6),
            ]),
        new(263,
            "disallowAutoRepeat=false;dischargeAttributeID=6;durationAttributeID=51;effectCateg" +
            "oryID=2;electronicChance=false;falloffAttributeID=328;guid=\"effects.Barrage\";isAss" +
            "istance=false;isOffensive=true;isWarpSafe=false;name=\"barrage\";propulsionChance=fa" +
            "lse;rangeAttributeID=54;rangeChance=false;trackingSpeedAttributeID=160",
            []),
        new(395,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"evasiveManeuveringAgilityBonu" +
            "sPostPercentAgilityShip\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "ItemModifier", 70, 151, 6),
            ]),
        new(413,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"gunnerySkillBoostTurretSpeeBo" +
            "nus\";propulsionChance=false;rangeChance=false",
            [
                new("itemID", "ItemModifier", 441, 280, 0),
            ]),
        new(414,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"gunneryTurretSpeeBonusPostPer" +
            "centSpeedLocationShipModulesRequiringGunnery\";propulsionChance=false;rangeChance=f" +
            "alse",
            [
                new("shipID", "LocationRequiredSkillModifier", 51, 441, 6, Skill: 3300),
            ]),
        new(453,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"minmatarFrigateSkillLevelPreM" +
            "ulShipBonusMFShip\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "ItemModifier", 460, 280, 0),
            ]),
        new(460,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"caldariFrigateSkillLevelPreMu" +
            "lShipBonusCFShip\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "ItemModifier", 463, 280, 0),
            ]),
        new(520,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"caldariCruiserSkillLevelPreMu" +
            "lShipBonusCCShip\";propulsionChance=false;rangeChance=false",
            [
                new("shipID", "ItemModifier", 487, 280, 0),
            ]),
        new(581,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"weaponUpgradesCpuNeedBonusPos" +
            "tPercentCpuLocationShipModulesRequiringGunnery\";propulsionChance=false;rangeChance" +
            "=false",
            [
                new("shipID", "LocationRequiredSkillModifier", 50, 310, 6, Skill: 3300),
                new("shipID", "LocationRequiredSkillModifier", 50, 310, 6, Skill: 55033),
            ]),
        new(582,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"rapidFiringRofBonusPostPercen" +
            "tSpeedLocationShipModulesRequiringGunnery\";propulsionChance=false;rangeChance=fals" +
            "e",
            [
                new("shipID", "LocationRequiredSkillModifier", 51, 293, 6, Skill: 3300),
            ]),
        new(587,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"surgicalStrikeDamageMultiplie" +
            "rBonusPostPercentDamageMultiplierLocationShipGroupEnergyWeapon\";propulsionChance=f" +
            "alse;rangeChance=false",
            [
                new("shipID", "LocationGroupModifier", 64, 292, 6, Group: 53),
            ]),
        new(588,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"surgicalStrikeDamageMultiplie" +
            "rBonusPostPercentDamageMultiplierLocationShipGroupProjectileWeapon\";propulsionChan" +
            "ce=false;rangeChance=false",
            [
                new("shipID", "LocationGroupModifier", 64, 292, 6, Group: 55),
            ]),
        new(589,
            "disallowAutoRepeat=false;effectCategoryID=0;electronicChance=false;guid=\"\";isAssis" +
            "tance=false;isOffensive=false;isWarpSafe=false;name=\"surgicalStrikeDamageMultiplie" +
            "rBonusPostPercentDamageMultiplierLocationShipGroupHybridWeapon\";propulsionChance=f" +
            "alse;rangeChance=false",
            [
                new("shipID", "LocationGroupModifier", 64, 292, 6, Group: 74),
            ]),
    ];
}

