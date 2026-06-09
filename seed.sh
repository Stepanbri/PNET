#!/usr/bin/env bash
#
# seed.sh – naplní databázi testovacím balíčkem (50 Rozstřel + 50 Výběr + STEM).
# Komunikuje přes REST API běžícího serveru, takže server musí běžet:
#     dotnet run --project Axiom.Server
#
# Použití:
#     ./seed.sh [BASE_URL] [USERNAME] [PASSWORD]
# Výchozí:
#     BASE_URL=http://localhost:5032  USERNAME=seed  PASSWORD=seed
#
set -u

BASE_URL="${1:-http://localhost:5032}"
USERNAME="${2:-seed}"
PASSWORD="${3:-seed}"
PACK_NAME="Testovací balíček (50+50)"
PACK_CATEGORY="Matematika"

# Počty otázek – lze přepsat proměnnými prostředí
ROZSTREL_COUNT="${ROZSTREL_COUNT:-50}"
VYBER_COUNT="${VYBER_COUNT:-50}"
STEM_COUNT="${STEM_COUNT:-8}"

# --- pomocné funkce -----------------------------------------------------------

# Vytáhne číselné "id" z JSON odpovědi bez závislosti na jq.
json_id() { grep -o '"id":[0-9]*' | head -1 | grep -o '[0-9]*'; }

post() { # post <path> <json-body>
  curl -s -X POST "$BASE_URL/$1" -H "Content-Type: application/json" -d "$2"
}

add_question() { # add_question <pack> <type> <text> <answer> <choicesJson> <time>
  local body
  body=$(printf '{"Type":"%s","Text":"%s","ExpectedAnswer":"%s","Choices":%s,"TimeLimitSeconds":%s}' \
    "$2" "$3" "$4" "$5" "$6")
  post "api/questionpacks/$1/questions" "$body" > /dev/null
}

# --- 1) uživatel --------------------------------------------------------------

echo "→ Server: $BASE_URL"
echo "→ Registrace / přihlášení uživatele '$USERNAME'…"

RESP=$(post "api/auth/register" "{\"Username\":\"$USERNAME\",\"Password\":\"$PASSWORD\"}")
USER_ID=$(echo "$RESP" | json_id)

if [ -z "$USER_ID" ]; then
  # už existuje → přihlásit
  RESP=$(post "api/auth/login" "{\"Username\":\"$USERNAME\",\"Password\":\"$PASSWORD\"}")
  USER_ID=$(echo "$RESP" | json_id)
fi

if [ -z "$USER_ID" ]; then
  echo "✗ Nepodařilo se získat uživatele. Odpověď: $RESP"
  echo "  (Běží server na $BASE_URL?)"
  exit 1
fi
echo "  uživatel id=$USER_ID"

# --- 2) balíček ---------------------------------------------------------------

echo "→ Vytvářím balíček '$PACK_NAME'…"
RESP=$(post "api/questionpacks" "{\"Name\":\"$PACK_NAME\",\"Category\":\"$PACK_CATEGORY\",\"CreatorId\":$USER_ID}")
PACK_ID=$(echo "$RESP" | json_id)
if [ -z "$PACK_ID" ]; then
  echo "✗ Nepodařilo se vytvořit balíček. Odpověď: $RESP"
  exit 1
fi
echo "  balíček id=$PACK_ID"

# --- 3) otázky ----------------------------------------------------------------

echo "→ Přidávám $ROZSTREL_COUNT Rozstřel otázek…"
for i in $(seq 1 "$ROZSTREL_COUNT"); do
  ans=$(( i * 7 + 3 ))
  add_question "$PACK_ID" "Rozstrel" "Rozstřel #$i: kolik je ($i × 7) + 3?" "$ans" "[]" 20
  printf '\r  %d/%d' "$i" "$ROZSTREL_COUNT"
done
echo

echo "→ Přidávám $VYBER_COUNT Výběr otázek…"
for i in $(seq 1 "$VYBER_COUNT"); do
  correct=$(( i * 6 ))
  d1=$(( correct + 1 )); d2=$(( correct - 1 )); d3=$(( correct + 2 ))
  choices=$(printf '["%s","%s","%s","%s"]' "$correct" "$d1" "$d2" "$d3")
  add_question "$PACK_ID" "Vyber" "Výběr #$i: kolik je $i × 6?" "$correct" "$choices" 15
  printf '\r  %d/%d' "$i" "$VYBER_COUNT"
done
echo

if [ "$STEM_COUNT" -gt 0 ]; then
  echo "→ Přidávám $STEM_COUNT STEM otázek (pro duel o hlavní město)…"
  for i in $(seq 1 "$STEM_COUNT"); do
    add_question "$PACK_ID" "STEM" "STEM #$i: Načrtni postup řešení rovnice ${i}x + 2 = 10 a urči x." "x = $(( (10 - 2) / i ))" "[]" 60
    printf '\r  %d/%d' "$i" "$STEM_COUNT"
  done
  echo
fi

# --- 4) shrnutí ---------------------------------------------------------------

echo "→ Hotovo. Kontrola (balíček id=$PACK_ID):"
curl -s "$BASE_URL/api/questionpacks/$PACK_ID" \
  | grep -o '"rozstrelCount":[0-9]*,"vyberCount":[0-9]*,"stemCount":[0-9]*,"totalCount":[0-9]*' \
  || echo "  (nepodařilo se načíst souhrn, ale otázky byly odeslány)"

echo
echo "✓ Balíček '$PACK_NAME' je připraven. V lobby ho přidej tlačítkem '+ Přidat balíček'."
