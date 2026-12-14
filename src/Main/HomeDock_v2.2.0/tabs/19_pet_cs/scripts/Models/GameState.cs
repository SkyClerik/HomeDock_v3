using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Tab_19_pet_cs.Models
{
    public class GameState
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "Астра";

        [JsonPropertyName("gold")]
        public int Gold { get; set; } = 500;

        [JsonPropertyName("energy")]
        public int Energy { get; set; } = 100;

        [JsonPropertyName("hunger")]
        public int Hunger { get; set; } = 80;

        [JsonPropertyName("exp")]
        public int Exp { get; set; } = 0;

        [JsonPropertyName("level")]
        public int Level { get; set; } = 1;

        [JsonPropertyName("activeLocation")]
        public string ActiveLocation { get; set; } = "base_camp";

        [JsonPropertyName("castProgress")]
        public double CastProgress { get; set; } = 0;

        [JsonPropertyName("currentArt")]
        public string CurrentArt { get; set; } = "default";

        [JsonPropertyName("isSleeping")]
        public bool IsSleeping { get; set; } = false;

        [JsonPropertyName("isVisible")]
        public bool IsVisible { get; set; } = true;

        [JsonPropertyName("equipment")]
        public Dictionary<string, ItemStack?> Equipment { get; set; } = new()
        {
            { "rod", null },
            { "pickaxe", null },
            { "axe", null },
            { "sickle", null },
            { "shovel", null }
        };

        [JsonPropertyName("bag")]
        public List<ItemStack?> Bag { get; set; } = new();

        [JsonPropertyName("lockedSlots")]
        public List<int> LockedSlots { get; set; } = new();

        [JsonPropertyName("caughtHistory")]
        public Dictionary<string, int> CaughtHistory { get; set; } = new();
    }

    public class ItemStack
    {
        [JsonPropertyName("itemId")]
        public string ItemId { get; set; } = string.Empty;

        [JsonPropertyName("lootId")]
        public string? LootId { get; set; }

        [JsonPropertyName("count")]
        public int Count { get; set; } = 1;

        [JsonPropertyName("enhance")]
        public int Enhance { get; set; } = 0;

        [JsonPropertyName("durability")]
        public int Durability { get; set; } = 100;

        public ItemStack Clone()
        {
            return new ItemStack
            {
                ItemId = ItemId,
                LootId = LootId,
                Count = Count,
                Enhance = Enhance,
                Durability = Durability
            };
        }
    }
}
