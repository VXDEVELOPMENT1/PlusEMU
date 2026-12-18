-- Habbo's effect furni give the avatar effect of their furnidata custom params while a player stands on them. A use does nothing.
UPDATE furniture
SET interaction_type = 'standing_effect',
    interaction_modes_count = 1,
    effect_id = CASE item_name WHEN 'olympics_c16_treadmill' THEN 194 WHEN 'olympics_c16_crosstrainer' THEN 195 ELSE 193 END
WHERE item_name IN ('olympics_c16_trampoline', 'olympics_c16_treadmill', 'olympics_c16_crosstrainer',
    'smiley_c23_trampoline1', 'smiley_c23_trampoline2', 'smiley_c23_trampoline3', 'smiley_c23_trampoline4',
    'xmas_c18_bounceycastle', 'mushroom_c21_bouncymushroom', 'xmas_c24_pogoball', 'nft_h26_discobed');

-- A placed effect furni shows 0 until a player steps onto it.
UPDATE items i JOIN furniture f ON f.id = i.base_item
SET i.extra_data = '0'
WHERE f.item_name IN ('olympics_c16_trampoline', 'olympics_c16_treadmill', 'olympics_c16_crosstrainer',
    'smiley_c23_trampoline1', 'smiley_c23_trampoline2', 'smiley_c23_trampoline3', 'smiley_c23_trampoline4',
    'xmas_c18_bounceycastle', 'mushroom_c21_bouncymushroom', 'xmas_c24_pogoball', 'nft_h26_discobed')
    AND i.extra_data <> '0';
