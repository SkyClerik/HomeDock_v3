(function () {
  const src = document.currentScript ? document.currentScript.src : '';
  const m = src.match(/(tabs\/[^\/]+)\/config\/images\.js/i);
  const IMG_DIR = (m ? m[1] : 'tabs/17_pet') + '/images/';

  const FILES = {
    // Эмоции персонажа
    char_default: 'char_default.webp',
    char_happy:   'char_happy.webp',
    char_hungry:  'char_hungry.webp',
    char_tired:   'char_tired.webp',
    char_sleep:   'char_sleep.webp',
    char_angry:   'char_angry.webp',
    char_work:    'char_work.webp',

    // Предметы и инструменты
    item_rod_basic:     'item_rod_basic.webp',
    item_pickaxe_basic: 'item_pickaxe_basic.webp',
    item_axe_basic:     'item_axe_basic.webp',
    item_sickle_basic:  'item_sickle_basic.webp',
    item_shovel_basic:  'item_shovel_basic.webp',
    item_black_stone:   'item_black_stone.webp',
    item_repair_kit:    'item_repair_kit.webp',
    item_fish_pie:      'item_fish_pie.webp',

    // Добыча (рыба, руда, дерево, травы, клады)
    loot_old_boot:        'loot_old_boot.webp',
    loot_crucian:         'loot_crucian.webp',
    loot_river_trout:     'loot_river_trout.webp',
    loot_golden_carp:     'loot_golden_carp.webp',
    loot_iron_ore:        'loot_iron_ore.webp',
    loot_mythril_crystal: 'loot_mythril_crystal.webp',
    loot_ash_log:         'loot_ash_log.webp',
    loot_spirit_branch:   'loot_spirit_branch.webp',
    loot_wild_herb:       'loot_wild_herb.webp',
    loot_moon_flower:     'loot_moon_flower.webp',
    loot_ancient_coin:    'loot_ancient_coin.webp',
    loot_relic_chest:     'loot_relic_chest.webp',

    // Локации
    loc_base_camp:     'loc_base_camp.webp',
    loc_village_pond:  'loc_village_pond.webp',
    loc_forest_river:  'loc_forest_river.webp',
    loc_iron_mine:     'loc_iron_mine.webp',
    loc_ancient_woods: 'loc_ancient_woods.webp',
    loc_herb_meadow:   'loc_herb_meadow.webp',
    loc_ancient_ruins: 'loc_ancient_ruins.webp'
  };

  window.PetImages = {
    getUrl(key) {
      const file = FILES[key];
      return file ? (IMG_DIR + file) : '';
    },

    getCharUrl(emotionKey) {
      return this.getUrl('char_' + emotionKey) || this.getUrl('char_default');
    },

    renderIcon(key, fallbackEmoji, sizePx = 32, extraStyle = '') {
      const url = this.getUrl(key);
      const fontSize = Math.round(sizePx * 0.78);
      if (!url) {
        return '<span style="font-size:' + fontSize + 'px;' + extraStyle + '">' + (fallbackEmoji || '📦') + '</span>';
      }
      return '<img src="' + url + '" style="width:' + sizePx + 'px; height:' + sizePx + 'px; object-fit:contain; display:inline-block; pointer-events:none;' + extraStyle + '" ' +
             'onerror="this.outerHTML=\'<span style=\\\'font-size:' + fontSize + 'px;' + extraStyle + '\\\'>' + (fallbackEmoji || '📦') + '</span>\'">';
    }
  };
})();
