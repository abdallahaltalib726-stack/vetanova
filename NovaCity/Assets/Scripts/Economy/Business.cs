using System;

namespace Vetanova.Economy
{
    public static class BusinessIds
    {
        public const string JuiceStand = "juice";
        public const string Bakery = "bakery";
        public const string ToyShop = "toys";
        public const string CarWash = "carwash";
    }

    public enum StockMode
    {
        /// <summary>Units are made or bought in the morning (juice, bread, toys). No stock, no sale.</summary>
        Prepared,
        /// <summary>No stock: each sale costs supplies when it happens, but only so many customers fit in an hour (car wash).</summary>
        Service,
    }

    public enum QualityTier
    {
        /// <summary>Normal ingredients. Quality 0.5.</summary>
        Standard,
        /// <summary>Better ingredients at <see cref="BusinessConfig.PremiumUnitCost"/>. Quality 0.8.</summary>
        Premium,
    }

    /// <summary>One of the four MVP businesses. All numbers per unit are in Nova coins.</summary>
    [Serializable]
    public sealed class BusinessConfig
    {
        public string Id;
        public string NameKey;
        public string UnitKey;
        public int UnlockLevel = 1;
        public StockMode Mode = StockMode.Prepared;
        public string DefaultLocation = LocationIds.Park;

        /// <summary>One-off cost the first time this business opens.</summary>
        public int SetupCost;
        /// <summary>Variable cost per unit at standard quality.</summary>
        public int UnitCost;
        public int PremiumUnitCost;

        /// <summary>The price most customers call "fair". Drives the price feeling hint and AI competitors.</summary>
        public float FairPrice;
        /// <summary>The most an average customer would pay at standard quality and reputation 0.5.</summary>
        public float AverageWillingness;
        public int DefaultPrice;
        public int MaxPrice;

        public int DefaultUnits;
        public int MaxUnits;
        public int UnitStep;
        public int RestockUnits;

        /// <summary>Share of unsold units kept for tomorrow (0 = all spoil, 1 = all kept).</summary>
        public float CarryOverShare;
        /// <summary>Storage fee: coins per started 10 units kept overnight.</summary>
        public int StoragePerTenUnits;

        /// <summary>Customers one person can serve per hour. More than that leave ("too busy").</summary>
        public int ServeCapacityPerHour;
        public int HelperWage;
        public int HelperCapacity;

        public int PromoteCost;
        /// <summary>1 = need follows the weather's thirst multiplier (juice); 0 = weather does not change need.</summary>
        public float WeatherSensitivity;
        /// <summary>Need multiplier during rain hours (car wash: nobody washes a car in the rain).</summary>
        public float RainNeedMultiplier = 1f;
        /// <summary>Need multiplier on the day after rain or a sandstorm (dirty cars).</summary>
        public float AfterMessNeedMultiplier = 1f;
        /// <summary>Closed during a power cut.</summary>
        public bool NeedsPower;

        public UpgradeConfig Upgrade;

        public int UnitCostFor(QualityTier tier) => tier == QualityTier.Premium ? PremiumUnitCost : UnitCost;
        public static float QualityOf(QualityTier tier) => tier == QualityTier.Premium ? 0.8f : 0.5f;
    }

    /// <summary>One equipment upgrade per business. Paid in cash, with murabaha, or leased with ijarah.</summary>
    [Serializable]
    public sealed class UpgradeConfig
    {
        public string Id;
        public int Cost;
        public float QualityBonus;
        public int CapacityBonus;
        public int MaxUnitsBonus;
        public float TrafficBonus;
    }

    /// <summary>What the player owns of one business. Saved with the game.</summary>
    [Serializable]
    public sealed class BusinessState
    {
        public string BusinessId;
        public bool Built;
        public float Reputation = 0.5f;
        /// <summary>Units carried over from yesterday (day-old bread, toys on the shelf).</summary>
        public int StockOnHand;
        /// <summary>What the units on hand cost (for profit and zakat).</summary>
        public int StockValue;
        public int DaysOpen;
        public bool HasUpgrade;
        /// <summary>True when the upgrade is leased (ijarah): the bank owns it and pays its repairs.</summary>
        public bool UpgradeLeased;
        /// <summary>Price and quality on the last day open; the copycat and the cheap competitor react to them.</summary>
        public int LastPrice;
        public float LastQuality = 0.5f;
    }

    public static class PersonaIds
    {
        public const string Bargain = "bargain";
        public const string Regular = "regular";
        public const string Quality = "quality";
        public const string Loyal = "loyal";
    }

    /// <summary>A kind of customer. Each simulated customer is one of these.</summary>
    [Serializable]
    public sealed class CustomerPersona
    {
        public string Id;
        /// <summary>Share of customers of this kind (all shares add up to 1).</summary>
        public float Share;
        /// <summary>Multiplies the business's average willingness to pay.</summary>
        public float PriceMultiplier = 1f;
        /// <summary>How much quality moves their limit: limit × (1 + QualityWeight × (quality − 0.5)).</summary>
        public float QualityWeight = 1f;
        /// <summary>Extra limit for the player's shop when its reputation is at least 0.6.</summary>
        public float LoyaltyBonus;
    }
}
