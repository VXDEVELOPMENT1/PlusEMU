-- Older gifts get the sender name, the sender figure and the product code that new gifts store. Idempotent.
UPDATE items i
    INNER JOIN furniture g ON g.id = i.base_item AND g.interaction_type = 'gift'
    LEFT JOIN users u ON BINARY CAST(u.id AS CHAR) = BINARY SUBSTRING_INDEX(SUBSTRING_INDEX(i.extra_data, CHAR(5 USING utf8mb4), 3), CHAR(5 USING utf8mb4), -1)
    LEFT JOIN furniture p ON BINARY CAST(p.id AS CHAR) = BINARY SUBSTRING_INDEX(SUBSTRING_INDEX(i.extra_data, CHAR(5 USING utf8mb4), 4), CHAR(5 USING utf8mb4), -1)
SET i.extra_data = CONCAT(i.extra_data, CHAR(5 USING utf8mb4), COALESCE(u.username, ''), CHAR(5 USING utf8mb4), COALESCE(u.look, ''), CHAR(5 USING utf8mb4), COALESCE(p.item_name, ''))
WHERE CHAR_LENGTH(i.extra_data) - CHAR_LENGTH(REPLACE(i.extra_data, CHAR(5 USING utf8mb4), '')) = 6;
