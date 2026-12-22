-- Habbo's vault: earnings wait here per category and type until the user claims them. Idempotent.
CREATE TABLE IF NOT EXISTS `user_income_rewards` (
  `user_id` int(11) NOT NULL,
  `category` tinyint(3) unsigned NOT NULL,
  `reward_type` tinyint(3) unsigned NOT NULL,
  `amount` int(11) NOT NULL,
  PRIMARY KEY (`user_id`, `category`, `reward_type`),
  CONSTRAINT `fk_user_income_rewards_user_id` FOREIGN KEY (`user_id`) REFERENCES `users` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
