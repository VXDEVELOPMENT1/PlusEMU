#!/usr/bin/env bash
# Rebuild Database/FreshInstall.sql from a MariaDB database that the emulator
# migrated to the newest version, without changes of its own.
# Schema comes from every table; rows only from the game-content tables below
# that exist, so no users, rooms, items or logs end up in the file.
# The file also lists the migrations it contains, so a new hotel does not run them again.
# Usage: scripts/build-fresh-install-sql.sh <mariadb container> <database>
set -euo pipefail
CONTAINER=${1:?mariadb container}
DB=${2:?database}
OUT="$(dirname "$0")/../Database/FreshInstall.sql"

CONTENT_TABLES="achievements acl_permissions badge_definitions
bots_pet_commands bots_pet_responses bots_responses campaign_calendar_rewards campaign_calendars
catalog_bot_presets catalog_club_offers catalog_deals catalog_items
catalog_offer_limited catalog_offer_products catalog_offers catalog_page_images
catalog_page_offers catalog_page_texts catalog_pages catalog_pet_races catalog_promotions
club_gift_offers collectible_collections collectible_levels collectible_mintable_items collectible_products
collectible_shop_offers crafting_altars_recipes
crafting_recipes crafting_recipes_ingredients daily_task_rewards daily_tasks furniture games_config groups_items habbicons
habbicon_collections moderation_presets moderation_preset_action_categories
moderation_preset_action_messages moderation_topics moderation_topic_actions mystery_box_prizes navigator_categories
quests recycler_levels recycler_prizes recycler_settings reward_tracks reward_track_prizes
reward_track_tasks reward_track_task_levels roles role_limits role_permissions room_chat_styles
room_models room_music_disc_definitions room_music_songs safety_quiz_questions safety_quizzes
server_landing server_locale server_rewards server_settings snowwar_token_offers talents
talents_sub_levels wordfilter"

# Upgraded hotels keep these for their old data; a new hotel never has them.
LEGACY_TABLES="wired_items"

dump() {
    # The first line of a MariaDB 11 dump enables sandbox mode, which older
    # clients reject, so it is dropped.
    docker exec "$CONTAINER" sh -c 'MYSQL_PWD="$MARIADB_ROOT_PASSWORD" exec mariadb-dump -uroot --skip-dump-date "$@"' sh "$@" |
        sed -E '/enable the sandbox mode/d; /^-- Host:/d; /^-- Dumping routines for database /d; s|/\*![0-9]+ DEFINER=`[^`]*`@`[^`]*`\*/||g; s/[[:blank:]]+$//'
}

query() {
    docker exec "$CONTAINER" sh -c 'MYSQL_PWD="$MARIADB_ROOT_PASSWORD" exec mariadb -uroot -N -e "$1"' sh "$1"
}

# Older and newer schemas name some content tables differently; dump the ones present.
existing=$(query "SELECT table_name FROM information_schema.tables WHERE table_schema = '$DB'")
tables=$(for table in $CONTENT_TABLES; do grep -qx "$table" <<< "$existing" && echo "$table"; done)
for table in $existing; do
    if [ "$table" != schema_migrations ] && ! grep -qw "$table" <<< "$CONTENT_TABLES" && [ -n "$(query "SELECT 1 FROM \`$DB\`.\`$table\` LIMIT 1")" ]; then
        echo "$table has rows but is not in CONTENT_TABLES" >&2
        exit 1
    fi
done
migrations=$(query "SELECT CONCAT('(', QUOTE(migration), ',', QUOTE(checksum), ',\'fresh_install\',UTC_TIMESTAMP(6))') FROM \`$DB\`.schema_migrations WHERE source <> 'running' ORDER BY migration")

{
    echo "-- PlusEMU fresh install: the full schema plus game content (catalog, furniture, roles, ...)."
    echo "-- Import into an empty database instead of Original Database.sql and the update scripts."
    echo "-- Regenerate with scripts/build-fresh-install-sql.sh after adding a migration."
    # Tables a later migration creates without naming a collation take the database default.
    echo "ALTER DATABASE CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;"
    # MariaDB 10.6 (Ubuntu 22.04) has no uca1400 collations.
    # shellcheck disable=SC2046
    dump --no-data --routines --triggers $(for table in $LEGACY_TABLES; do echo "--ignore-table=$DB.$table"; done) "$DB" |
        sed -E 's/ AUTO_INCREMENT=[0-9]+//; s/utf8mb4_uca1400_ai_ci/utf8mb4_unicode_ci/g'
    # shellcheck disable=SC2086
    dump --no-create-info --skip-triggers "$DB" $tables
    echo "INSERT INTO \`schema_migrations\` (\`migration\`, \`checksum\`, \`source\`, \`applied_at\`) VALUES"
    sed '$!s/$/,/; $s/$/;/' <<< "$migrations"
    # A new hotel starts with every limited edition unsold.
    if grep -qx catalog_offer_limited <<< "$existing"; then echo "UPDATE \`catalog_offer_limited\` SET \`sold\` = 0;"; fi
} > "$OUT"
echo "wrote $OUT ($(wc -c < "$OUT") bytes)"
