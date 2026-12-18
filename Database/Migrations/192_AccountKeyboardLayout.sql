-- Keyboard layout of an account: 0 QWERTY, 1 AZERTY, 2 QWERTZ. Idempotent: reruns keep stored values.

ALTER TABLE users_settings
  ADD COLUMN IF NOT EXISTS keyboard_layout TINYINT NOT NULL DEFAULT 0 AFTER volume;
