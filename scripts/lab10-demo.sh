#!/usr/bin/env bash
# Лаб. 10 — повний curl-сценарій для Git Bash.
# 1) В ОКРЕМОМУ терміналі:  dotnet run --project src/Api
# 2) Тут:                   bash scripts/lab10-demo.sh   (або API_URL=http://localhost:5081 bash ...)
set -u
API="${API_URL:-http://localhost:5080}"
JSON="Content-Type: application/json"

step() { printf '\n\033[1;36m=== %s\033[0m\n' "$1"; }
call() { curl -s -i "$@"; echo; }

if ! curl -s -o /dev/null "$API/health"; then
  echo "API не відповідає на $API. Спершу запустіть: dotnet run --project src/Api"; exit 1
fi

step "0. /health"
call "$API/health"

step "1. GET список (сторінка 1, по 5)"
call "$API/api/products?page=1&pageSize=5"

step "2. POST — створення (очікуємо 201 + Location)"
CREATED=$(curl -s -i -X POST "$API/api/products" -H "$JSON" \
  -d '{"sku":"A-100","name":"Цемент М400","unit":"мішок","quantity":40}')
echo "$CREATED"
ID=$(echo "$CREATED" | grep -o '"id":"[^"]*"' | head -1 | cut -d'"' -f4)
echo; echo "id = $ID"

step "3. GET за id (200)"
call "$API/api/products/$ID"

step "4. PUT — повна заміна (200)"
call -X PUT "$API/api/products/$ID" -H "$JSON" \
  -d '{"sku":"A-100","name":"Цемент М500","unit":"мішок","quantity":55}'

step "5. PUT з порожньою назвою (400 ValidationProblem)"
call -X PUT "$API/api/products/$ID" -H "$JSON" \
  -d '{"sku":"A-100","name":"","unit":"мішок","quantity":55}'

step "6. DELETE (204)"
call -X DELETE "$API/api/products/$ID"

step "7. GET того ж id після DELETE (404)"
call "$API/api/products/$ID"

step "8. POST з помилками в кількох полях (400, errors по полях)"
call -X POST "$API/api/products" -H "$JSON" -d '{"sku":"","name":"X","unit":"","quantity":-1}'

step "9. \"quantity\":\"abc\" (400, не 500)"
call -X POST "$API/api/products" -H "$JSON" -d '{"sku":"B-1","name":"Пісок","unit":"кг","quantity":"abc"}'

step "10. Порожнє тіло (400)"
call -X POST "$API/api/products" -H "$JSON"

step "11. Без Content-Type: application/json (415)"
call -X POST "$API/api/products" -d 'sku=A'

step "12. Дубль SKU (409 Conflict — DomainException)"
call -X POST "$API/api/products" -H "$JSON" -d '{"sku":"SKU-001","name":"Дубль","unit":"шт","quantity":1}'

step "13. Пошук кирилицею + пагінація"
curl -s -G "$API/api/products" --data-urlencode "search=цем" --data-urlencode "pageSize=5"; echo

step "14. low-stock?threshold=20"
curl -s "$API/api/products/low-stock?threshold=20"; echo

step "15. Неправильна сторінка (400)"
call "$API/api/products?page=0&pageSize=500"

step "16. Внутрішній виняток (500 без stack trace) — лише Development"
call "$API/api/diagnostics/error"

step "17. OpenAPI: шляхи в документі"
curl -s "$API/openapi/v1.json" | grep -o '"/[a-z/{}-]*"' | sort -u

echo; echo "Готово. Scalar UI: $API/scalar/v1"
