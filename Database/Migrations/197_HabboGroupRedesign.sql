-- Habbo's group redesign: invitation ids, the per-user "Allow group invites from" setting, member join dates,
-- Habbo's forum defaults and the forum readers behind the "Most Viewed" list. Idempotent.

SET @migration_197 = IF((SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE()
        AND TABLE_NAME = 'group_invitations' AND COLUMN_NAME = 'id') = 0,
    'ALTER TABLE `group_invitations` ADD UNIQUE KEY `group_user` (`group_id`, `user_id`), DROP PRIMARY KEY, ADD COLUMN `id` int(11) unsigned NOT NULL AUTO_INCREMENT PRIMARY KEY FIRST',
    'DO 0');
EXECUTE IMMEDIATE @migration_197;

-- 0 friends, 1 friends with a relationship status, 2 nobody.
ALTER TABLE `users_settings`
  ADD COLUMN IF NOT EXISTS `group_invitation_mode` tinyint(1) NOT NULL DEFAULT 0 AFTER `ignore_invites`;

ALTER TABLE `group_memberships`
  ADD COLUMN IF NOT EXISTS `joined_at` datetime(6) DEFAULT NULL,
  ADD KEY IF NOT EXISTS `group_joined_at` (`group_id`, `joined_at`);

UPDATE `group_memberships` m INNER JOIN `groups` g ON g.id = m.group_id SET m.joined_at = g.created WHERE m.joined_at IS NULL;

ALTER TABLE `group_forums`
  ALTER `post_permission` SET DEFAULT 1,
  ALTER `thread_permission` SET DEFAULT 1;

ALTER TABLE `group_forum_messages`
  ADD KEY IF NOT EXISTS `forum_recent` (`group_id`, `created_at`);

ALTER TABLE `group_forum_threads`
  DROP KEY IF EXISTS `forum_threads`,
  ADD KEY `forum_threads` (`group_id`, `pinned`, `last_message_id`);

CREATE TABLE IF NOT EXISTS `group_forum_readers` (
  `group_id` int(10) unsigned NOT NULL,
  `user_id` int(11) NOT NULL,
  `read_at` datetime(6) NOT NULL,
  PRIMARY KEY (`group_id`, `user_id`),
  KEY `forum_readers` (`group_id`, `read_at`),
  KEY `user_id` (`user_id`),
  CONSTRAINT `fk_group_forum_readers_group_id` FOREIGN KEY (`group_id`) REFERENCES `groups` (`id`) ON DELETE CASCADE,
  CONSTRAINT `fk_group_forum_readers_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
