using System;
using System.Collections.Generic;

namespace HomeDockGlobal
{
    /// <summary>
    /// Доступные эмоции и состояния ассистентки.
    /// </summary>
    public enum AssistEmotion
    {
        Attention,
        Error,
        QueenCatwalk,
        Update,
        Welcome,        
        Default,
        Happy,
        Hungry,
        Tired,
        Sleep,
        Angry,
        Work,
    }

    /// <summary>
    /// Запись в реестре портретов ассистентки.
    /// </summary>
    public struct AssistImageEntry
    {
        public AssistEmotion Emotion;
        public string Key;
        public string FileName;

        public AssistImageEntry(AssistEmotion emotion, string key, string fileName)
        {
            Emotion = emotion;
            Key = key;
            FileName = fileName;
        }
    }

    /// <summary>
    /// Глобальный каталог портретов ассистентки (assets/assistant/).
    /// </summary>
    public static class AssistImages
    {
        public const string BaseDir = "assets/assistant/";

        public static readonly List<AssistImageEntry> Registry = new()
        {
            new AssistImageEntry(AssistEmotion.Attention, "attention", "d_attention.webp"),
            new AssistImageEntry(AssistEmotion.Error, "error", "d_error.webp"),
            new AssistImageEntry(AssistEmotion.QueenCatwalk, "queen_catwalk", "d_queen_catwalk.webp"),
            new AssistImageEntry(AssistEmotion.Update, "update", "d_update.webp"),
            new AssistImageEntry(AssistEmotion.Welcome, "welcome", "d_welcome.webp"),
            new AssistImageEntry(AssistEmotion.Default, "default", "char_default.webp"),
            new AssistImageEntry(AssistEmotion.Happy, "happy", "char_happy.webp"),
            new AssistImageEntry(AssistEmotion.Hungry, "hungry", "char_hungry.webp"),
            new AssistImageEntry(AssistEmotion.Tired, "tired", "char_tired.webp"),
            new AssistImageEntry(AssistEmotion.Sleep, "sleep", "char_sleep.webp"),
            new AssistImageEntry(AssistEmotion.Angry, "angry", "char_angry.webp"),
            new AssistImageEntry(AssistEmotion.Work, "work", "char_work.webp"),
        };

        /// <summary>
        /// Возвращает относительный URL портрета по enum (например: AssistImages.GetAssist(AssistEmotion.Angry)).
        /// </summary>
        public static string GetAssist(AssistEmotion emotion)
        {
            foreach (var entry in Registry)
            {
                if (entry.Emotion == emotion)
                    return BaseDir + entry.FileName;
            }
            return BaseDir + "char_default.webp";
        }

        /// <summary>
        /// Возвращает относительный URL портрета по строковому ключу из JSON ("happy", "work" и т.д.).
        /// </summary>
        public static string GetAssistByKey(string? key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                string clean = key.Trim().ToLowerInvariant();
                foreach (var entry in Registry)
                {
                    if (entry.Key == clean)
                        return BaseDir + entry.FileName;
                }
            }
            return BaseDir + "char_default.webp";
        }
    }
}
