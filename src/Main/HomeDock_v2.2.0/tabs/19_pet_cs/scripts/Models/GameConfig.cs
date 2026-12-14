using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Tab_19_pet_cs.Models
{
    public class ItemConfig
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; set; } = "misc"; // tool, enhance_stone, repair, food

        [JsonPropertyName("slot")]
        public string? Slot { get; set; } // rod, pickaxe, axe, sickle, shovel

        [JsonPropertyName("stackable")]
        public bool Stackable { get; set; }

        [JsonPropertyName("price")]
        public int Price { get; set; }

        [JsonPropertyName("baseSpeedSec")]
        public int BaseSpeedSec { get; set; } = 45;

        [JsonPropertyName("maxDurability")]
        public int MaxDurability { get; set; } = 100;

        [JsonPropertyName("repairAmount")]
        public int RepairAmount { get; set; } = 40;

        [JsonPropertyName("hungerRestore")]
        public int HungerRestore { get; set; } = 30;

        [JsonPropertyName("energyRestore")]
        public int EnergyRestore { get; set; } = 20;

        [JsonPropertyName("tier")]
        public int Tier { get; set; }

        [JsonPropertyName("rarity")]
        public string? Rarity { get; set; }

        [JsonPropertyName("sellable")]
        public bool? Sellable { get; set; }

        [JsonPropertyName("icon")]
        public string Icon { get; set; } = "📦";

        [JsonPropertyName("desc")]
        public string Desc { get; set; } = string.Empty;
    }

    public class LocationConfig
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("activity")]
        public string Activity { get; set; } = "idle";

        [JsonPropertyName("toolType")]
        public string? ToolType { get; set; }

        [JsonPropertyName("minLevel")]
        public int MinLevel { get; set; } = 1;

        [JsonPropertyName("minEnhance")]
        public int MinEnhance { get; set; } = 0;

        [JsonPropertyName("stoneChance")]
        public int StoneChance { get; set; } = 0;

        [JsonPropertyName("desc")]
        public string Desc { get; set; } = string.Empty;
    }

    public class LootConfig
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("tier")]
        public int Tier { get; set; } = 1;

        [JsonPropertyName("rarityName")]
        public string RarityName { get; set; } = "Обычная";

        [JsonPropertyName("price")]
        public int Price { get; set; }

        [JsonPropertyName("exp")]
        public int Exp { get; set; }

        [JsonPropertyName("sellable")]
        public bool? Sellable { get; set; }

        [JsonPropertyName("icon")]
        public string Icon { get; set; } = "🐟";

        [JsonPropertyName("habitats")]
        public Dictionary<string, int> Habitats { get; set; } = new();
    }
}
