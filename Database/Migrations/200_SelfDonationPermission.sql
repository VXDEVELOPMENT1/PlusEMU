-- The wired sandbox donation tool gives furni for free, so only roles at the top security level get catalog.self_donation.
-- Idempotent.

INSERT IGNORE INTO acl_permissions (`key`, category, description, is_orphan)
VALUES ('catalog.self_donation', 'catalog', 'Give yourself furni with the wired sandbox donation tool.', FALSE);

INSERT IGNORE INTO role_permissions (role_id, permission_key)
SELECT id, 'catalog.self_donation' FROM roles WHERE security_level = 7;
