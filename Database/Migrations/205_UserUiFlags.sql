-- friend_bar_state holds every client UI flag bit: 1 friend bar open, 2 room tools open, 4 skip custom window warnings.
ALTER TABLE users_settings
  MODIFY COLUMN friend_bar_state INT NOT NULL DEFAULT 1;
