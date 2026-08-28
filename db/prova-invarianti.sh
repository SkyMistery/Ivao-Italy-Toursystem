#!/usr/bin/env bash
# =============================================================================
#  Prova che lo schema respinga da solo le violazioni di invarianti.test.sql
#
#  Fino a oggi il file si eseguiva a mano e il risultato lo contava una persona.
#  «CLAUDE.md» dice: «Ogni invariante nuovo si aggiunge qui, e deve FALLIRE se lo
#  si rompe» — una regola senza esecutore. Questo script è l'esecutore: carica lo
#  schema su un database usa-e-getta, esegue le violazioni con --force, conta i
#  rifiuti del server e li confronta con quelli attesi.
#
#  Uso:
#      db/prova-invarianti.sh                  # con il client mariadb nel PATH
#      MARIADB="docker exec -i toursystem-db mariadb" db/prova-invarianti.sh
#
#  Variabili: MARIADB, MARIADB_USER (root), MARIADB_PASSWORD (dev),
#             SCRATCH_DB (toursystem_invarianti), ATTESI (vedi sotto)
# =============================================================================
set -euo pipefail

cd "$(dirname "$0")/.."

MARIADB="${MARIADB:-mariadb}"
MARIADB_USER="${MARIADB_USER:-root}"
MARIADB_PASSWORD="${MARIADB_PASSWORD:-dev}"
SCRATCH_DB="${SCRATCH_DB:-toursystem_invarianti}"

# Quante violazioni il server deve respingere. È un numero atteso e non un
# minimo: se scende, un invariante è stato perso; se sale senza che nessuno
# aggiorni questa riga, è stato aggiunto un caso senza dichiararlo.
ATTESI="${ATTESI:-40}"

run() { $MARIADB -u"$MARIADB_USER" -p"$MARIADB_PASSWORD" "$@"; }

echo "→ database usa-e-getta: $SCRATCH_DB"
run -e "DROP DATABASE IF EXISTS \`$SCRATCH_DB\`; CREATE DATABASE \`$SCRATCH_DB\`;"

pulisci() { run -e "DROP DATABASE IF EXISTS \`$SCRATCH_DB\`;" >/dev/null 2>&1 || true; }
trap pulisci EXIT

echo "→ carico db/schema.sql"
# Senza --force: qui un errore è un errore. Uno schema che non si carica su
# MariaDB vera è già successo una volta (REVISIONE, sezione C).
run "$SCRATCH_DB" < db/schema.sql

echo "→ eseguo db/invarianti.test.sql"
esito="$(mktemp)"
run --force "$SCRATCH_DB" < db/invarianti.test.sql > "$esito" 2>&1 || true

respinti="$(grep -c '^ERROR' "$esito" || true)"

echo "→ violazioni respinte dal server: $respinti (attese: $ATTESI)"

if [ "$respinti" -ne "$ATTESI" ]; then
    echo
    echo "✗ Il conto non torna."
    echo "  Se hai AGGIUNTO un invariante: aggiorna ATTESI qui sopra."
    echo "  Se è SCESO: un vincolo che il server imponeva non lo impone più, e"
    echo "  qualcosa che credevamo impossibile adesso si può scrivere."
    echo
    echo "--- errori riportati dal server ---"
    grep '^ERROR' "$esito" || echo "(nessuno)"
    rm -f "$esito"
    exit 1
fi

rm -f "$esito"
echo "✓ lo schema regge: $respinti violazioni, $respinti rifiuti."
