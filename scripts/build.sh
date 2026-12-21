#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

assets=(StreamToolsHost/LICENSE.StreamTools)
failed=0
projects=0
actions=0

# Build libraries explicitly: dotnet test alone skips non-test projects.
while IFS= read -r -d '' project; do
  projects=$((projects + 1))
  echo "Checking $project"
  if ! dotnet build "$project" -c Release --nologo </dev/null ||
     ! dotnet test "$project" -c Release --no-build --nologo </dev/null; then
    failed=1
    continue
  fi

  # Only ship the top-level module and host assemblies, not tests or dependencies.
  case "$project" in
    */*/*|*.Tests.csproj) continue ;;
    */*) assets+=("${project%/*}/bin/Release/net481/$(basename "$project" .csproj).dll") ;;
  esac
done < <(git ls-files -z -- '*.csproj')

(( projects > 0 && failed == 0 )) || { echo "Project checks failed." >&2; exit 1; }

while IFS= read -r -d '' action; do
  assets+=("$action")
  actions=$((actions + 1))
done < <(git ls-files -z -- '*.sb')
(( actions > 0 )) || { echo "No tracked action imports found." >&2; exit 1; }

mkdir -p artifacts
out=$(mktemp -d "artifacts/release.XXXXXX")
echo "Staging in $out:"
for file in "${assets[@]}"; do
  name=${file##*/}
  [[ -s $file ]] || { echo "Missing or empty asset: $file" >&2; exit 1; }
  [[ ! -e "$out/$name" ]] || { echo "Duplicate asset: $name" >&2; exit 1; }
  cp "$file" "$out/$name"
  echo "  $name"
done
[[ -f "$out/StreamToolsHost.dll" ]] || { echo "Missing host DLL." >&2; exit 1; }
if [[ -n ${GITHUB_OUTPUT:-} ]]; then
  echo "directory=$out" >> "$GITHUB_OUTPUT"
fi
