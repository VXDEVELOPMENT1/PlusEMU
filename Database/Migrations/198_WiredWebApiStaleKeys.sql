-- Keys of a Web API add-on whose settings are gone (picked up, or made and never saved) stop working. Owners make new keys.
DELETE k FROM `wired_web_api_keys` k
WHERE NOT EXISTS (SELECT 1 FROM `wired_item_configurations` c WHERE c.`item_id` = k.`item_id`);
