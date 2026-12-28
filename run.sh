#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

if [ -x "./Avalo" ]; then
    exec ./Avalo "$@"
elif command -v dotnet >/dev/null 2>&1; then
    exec dotnet run --project Avalo.csproj -- "$@"
else
    echo "Ошибка: не найден ни готовый файл ./Avalo, ни установленный dotnet SDK."
    exit 1
fi
