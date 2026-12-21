-- The console pages older messages and delivers offline Habbicons, so a log row keeps its Habbicon id and an offline row points at its log row. Idempotent.
ALTER TABLE `chatlogs_console`
    ADD COLUMN IF NOT EXISTS `habbicon_id` INT UNSIGNED NOT NULL DEFAULT 0 AFTER `message`,
    ADD INDEX IF NOT EXISTS `conversation` (`from_id`, `to_id`, `id`);

ALTER TABLE `messenger_offline_messages`
    ADD COLUMN IF NOT EXISTS `message_id` INT NULL DEFAULT NULL;
