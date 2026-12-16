using System;

namespace HomeDockGlobal.Signals
{
    /// <summary>
    /// Сигнал для вывода уведомления или реплики в угловом виджете ассистента.
    /// </summary>
    public struct AssistantNotifySignal
    {
        public string Title;        // Заголовок карточки (может быть пустым)
        public string Text;         // Текст сообщения
        public string Art;          // Эмоция: default | happy | work | tired | sleep | angry | hungry
        public int DurationMs;      // Время показа в мс (по умолчанию 6000)
    }

    /// <summary>
    /// Сигнал обновления живого статуса питомца/игры для карточки при клике по аватару.
    /// </summary>
    public struct AssistantPetStatusSignal
    {
        public string Name;
        public int Level;
        public int Gold;
        public int Energy;
        public string LocationName;
        public bool IsSleeping;
        public bool IsWorking;
        public int ProgressPct;
        public string CurrentArt;
        public string SourceModuleKey; // Ключ модуля игры, куда слать команды «На Базу» / «Спать»
    }
}
