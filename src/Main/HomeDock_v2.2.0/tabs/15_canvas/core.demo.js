(function () {
  const App = window.MachApp;
  if (!App) return;

  App.loadDemoScheme = function () {
    this.project.globalTickMs = 1000;
    this.project.nodes = [
      // Группа-рамка для визуального зонирования
      {
        id: 'n_grp_prod', type: 'text', label: 'ДОБЫЧА, ПЛАВКА И ТЕХНОЛОГИИ (FX)',
        x: 250, y: 200, boxWidth: 440, boxHeight: 320
      },

      // 1. Источник руды (ускоряется от FX)
      {
        id: 'n_mine', type: 'source', label: 'Шахта', x: 100, y: 120,
        initialValue: 0, rate: 2,
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 2. Пул руды
      {
        id: 'n_ore', type: 'pool', label: 'Руда', x: 260, y: 120,
        initialValue: 10, capacity: 200, flowMode: 'passive',
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 3. Конвертер с ЛОКАЛЬНЫМ тиком (2000 мс вместо мирового 1000 мс)
      {
        id: 'n_smelter', type: 'converter', label: 'Плавильня', x: 410, y: 120,
        initialValue: 0, inputCost: 3, outputAmount: 1,
        localMode: true, localIntervalMs: 2000, haltDurationMs: 0
      },

      // 4. Пул слитков
      {
        id: 'n_ingots', type: 'pool', label: 'Слитки', x: 560, y: 120,
        initialValue: 6, capacity: 100, flowMode: 'passive',
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 5. Формула FX: каждые 2 слитка дают +1 к добыче шахты
      {
        id: 'n_fx_tech', type: 'register', label: 'Бонус FX', x: 260, y: 280,
        initialValue: 0, expression: 'floor(a / 2)',
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 6. Шлюз (Gate): ковка раз в 3 секунды, чтобы слитки успевали накапливаться и разгонять FX
      {
        id: 'n_forge_gate', type: 'gate', label: 'Кузница %', x: 720, y: 120,
        initialValue: 0, gateMode: 'probabilistic',
        localMode: true, localIntervalMs: 3000, haltDurationMs: 0
      },

      // 7. Пул обычных мечей
      {
        id: 'n_swords', type: 'pool', label: 'Мечи', x: 720, y: 280,
        initialValue: 0, capacity: 50, flowMode: 'passive',
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 8. Пул редких артефактов
      {
        id: 'n_relics', type: 'pool', label: 'Артефакты', x: 890, y: 120,
        initialValue: 0, capacity: 50, flowMode: 'passive',
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 9. Задержка (Delay): караван везёт мечи 3 тика
      {
        id: 'n_caravan', type: 'delay', label: 'Караван (3t)', x: 560, y: 280,
        initialValue: 0, delayTicks: 3,
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 10. Обменник (Trader): меняет 1 Артефакт + 5 Руды на 15 Золота и 1 Славу
      {
        id: 'n_guild', type: 'trader', label: 'Гильдия', x: 890, y: 280,
        initialValue: 0,
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 11. Главный пул Золота
      {
        id: 'n_gold', type: 'pool', label: 'Золото', x: 720, y: 430,
        initialValue: 10, capacity: 500, flowMode: 'passive',
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 12. Сток (Drain): налог на содержание армии
      {
        id: 'n_tax', type: 'drain', label: 'Налог', x: 540, y: 430,
        initialValue: 0, pullRate: 1,
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      },

      // 13. Условие победы (End Condition): остановка при 100 Золота
      {
        id: 'n_win', type: 'end', label: 'Победа', x: 890, y: 430,
        initialValue: 0, operator: '>=', threshold: 100,
        localMode: false, localIntervalMs: 1000, haltDurationMs: 0
      }
    ];

    this.project.links = [
      // Добыча и переплавка
      { id: 'l_mine_ore', kind: 'resource', from: 'n_mine', to: 'n_ore', formula: '2', label: '2' },
      { id: 'l_ore_smelt', kind: 'resource', from: 'n_ore', to: 'n_smelter', formula: '3', label: '3' },
      { id: 'l_smelt_ing', kind: 'resource', from: 'n_smelter', to: 'n_ingots', formula: '1', label: '1' },

      // Логика FX: читаем Слитки (a) и ускоряем стрелку добычи Шахты (+)
      { id: 'l_ing_fx', kind: 'state', from: 'n_ingots', to: 'n_fx_tech', formula: 'a', label: 'a' },
      { id: 'l_fx_boost', kind: 'state', from: 'n_fx_tech', to: 'l_mine_ore', formula: '+', label: '+' },

      // Ковка через Gate (70% мечи, 30% артефакты)
      { id: 'l_ing_gate', kind: 'resource', from: 'n_ingots', to: 'n_forge_gate', formula: '2', label: '2' },
      { id: 'l_gate_sword', kind: 'resource', from: 'n_forge_gate', to: 'n_swords', formula: '70%', label: '70%' },
      { id: 'l_gate_relic', kind: 'resource', from: 'n_forge_gate', to: 'n_relics', formula: '30%', label: '30%' },

      // Продажа мечей через караван (Delay 3 тика -> +5 золота)
      { id: 'l_sword_car', kind: 'resource', from: 'n_swords', to: 'n_caravan', formula: '1', label: '1' },
      { id: 'l_car_gold', kind: 'resource', from: 'n_caravan', to: 'n_gold', formula: '5', label: '5' },

      // Обмен в Гильдии (Trader): 1 Артефакт + 5 Руды -> 15 Золота + 1 в Налог
      { id: 'l_rel_guild', kind: 'resource', from: 'n_relics', to: 'n_guild', formula: '1', label: '1' },
      { id: 'l_ore_guild', kind: 'resource', from: 'n_ore', to: 'n_guild', formula: '5', label: '5' },
      { id: 'l_guild_gold', kind: 'resource', from: 'n_guild', to: 'n_gold', formula: '15', label: '15' },
      { id: 'l_guild_tax', kind: 'resource', from: 'n_guild', to: 'n_tax', formula: '1', label: '1' },

      // Налог и условие победы
      { id: 'l_gold_tax', kind: 'resource', from: 'n_gold', to: 'n_tax', formula: '1', label: '1' },
      { id: 'l_gold_win', kind: 'state', from: 'n_gold', to: 'n_win', formula: '>= 100', label: '>= 100' }
    ];

    this.resetSimulationState();
  };
})();
