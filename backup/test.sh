#!/bin/sh
# Checks that a backup brings back lost data. Uses its own copy of the app, not yours. Needs curl.
set -eu
cd "$(dirname "$0")/.."

export COMPOSE_PROJECT_NAME=ppi-backup-test PPI_PORT=18080 PPI_DB_PORT=15433
PPI_BACKUP_DIR=$(mktemp -d)
export PPI_BACKUP_DIR
api=http://localhost:$PPI_PORT/api/parts

clean_up() {
  docker compose exec -T backup sh -c 'rm -rf /backups/* /backups/.partial.dump' || true
  docker compose down --volumes
  rmdir "$PPI_BACKUP_DIR"
}
trap clean_up EXIT

fail() {
  echo "FAILED: $*" >&2
  docker compose logs backup >&2
  exit 1
}
backup() { docker compose exec -T backup ppi-backup "$@"; }
newest() { backup list | tail -n 1 | cut -d ' ' -f 1; }
add_part() { curl -fsS -o /dev/null -H 'Content-Type: application/json' -d "{\"name\":\"$1\",\"quantityInStock\":7}" "$api"; }
has_part() { curl -fsS "$api" | grep -q "\"$1\""; }
restart_app() {
  docker compose restart app
  curl -fsS --retry 30 --retry-delay 1 --retry-all-errors -o /dev/null "$api"
}

# Waits until the service is healthy, which takes a first backup.
docker compose up --build --detach --wait --wait-timeout 120
[ -n "$(newest)" ] || fail "There is no first backup."

add_part before-backup
backup now
good=$(newest)
add_part after-backup

echo "A damaged backup is refused, and changes nothing."
docker compose exec -T backup sh -c "head -c 20000 /backups/$good > /backups/damaged.dump"
if backup restore damaged.dump; then fail "It restored a damaged backup."; fi
has_part after-backup || fail "The damaged backup changed the data."

echo "A good backup brings back what was there."
backup restore "$good"
undo=$(newest)
restart_app
has_part before-backup || fail "The part from the backup is missing."
if has_part after-backup; then fail "The part from after the backup is still there."; fi

echo "A restore can be undone."
backup restore "$undo"
restart_app
has_part after-backup || fail "The undo didn't bring the part back."

echo "PASSED"
