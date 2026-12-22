-- Gives six credit furni the value in their name, like the other credit furni. Without a value they cannot be redeemed.
-- A furni keeps 0 when a page without a required permission sells it for fewer credits than it would pay out.
-- A value the hotel set stays. Idempotent.
UPDATE furniture f
JOIN (
    SELECT 'CF_250_butterfly' AS item_name, 250 AS credits
    UNION ALL SELECT 'CF_250_gradedcard', 250
    UNION ALL SELECT 'CF_350_bottlecooler', 350
    UNION ALL SELECT 'CF_350_gun', 350
    UNION ALL SELECT 'CF_500_grandfatherclock', 500
    UNION ALL SELECT 'CF_750_liquidgold', 750) v ON v.item_name = f.item_name
SET f.behaviour_data = v.credits
WHERE f.interaction_type = 'exchange' AND f.behaviour_data = 0
  AND NOT EXISTS (
      SELECT 1 FROM catalog_offer_products op
      JOIN catalog_offers o ON o.id = op.offer_id
      JOIN catalog_page_offers po ON po.offer_id = o.id
      JOIN catalog_pages p ON p.id = po.page_id
      WHERE op.furniture_id = f.id AND COALESCE(p.required_permission, '') = '' AND o.cost_credits < v.credits * op.amount);
