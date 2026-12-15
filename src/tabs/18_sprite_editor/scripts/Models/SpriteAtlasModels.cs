using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Tab_20_sprite_editor.Models
{
    public class SpriteEntry
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "sprite_0";

        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }

        [JsonPropertyName("w")]
        public int W { get; set; } = 64;

        [JsonPropertyName("h")]
        public int H { get; set; } = 64;
    }

    public class AtlasProjectData
    {
        [JsonPropertyName("imageName")]
        public string ImageName { get; set; } = string.Empty;

        [JsonPropertyName("imageUrl")]
        public string ImageUrl { get; set; } = string.Empty;

        [JsonPropertyName("imageWidth")]
        public int ImageWidth { get; set; } = 512;

        [JsonPropertyName("imageHeight")]
        public int ImageHeight { get; set; } = 512;

        [JsonPropertyName("sprites")]
        public List<SpriteEntry> Sprites { get; set; } = new();
    }
}
