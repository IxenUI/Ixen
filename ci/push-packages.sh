#!/usr/bin/env bash
set -u

folder="$1"
version="$2"
source="${IXEN_PUSH_SOURCE:-https://api.nuget.org/v3/index.json}"
content="${IXEN_PUSH_CONTENT:-https://api.nuget.org/v3-flatcontainer}"

shopt -s nullglob
packages=("$folder"/*."$version".nupkg)

if [ ${#packages[@]} -eq 0 ]; then
  echo "::error::No package of version $version in $folder"
  exit 1
fi

pushed=0
present=0
refused=()

for package in "${packages[@]}"; do
  name="$(basename "$package")"
  id="${name%."$version".nupkg}"
  lower="$(printf '%s' "$id" | tr '[:upper:]' '[:lower:]')"

  if output="$(dotnet nuget push "$package" --api-key "$NUGET_API_KEY" --source "$source" 2>&1)"; then
    echo "pushed   $id"
    pushed=$((pushed + 1))
    continue
  fi

  if printf '%s' "$output" | grep -q 'already exists and cannot be modified' \
    || curl -sfL -o /dev/null "$content/$lower/$version/$lower.nuspec"; then
    echo "present  $id"
    present=$((present + 1))
    continue
  fi

  echo "REFUSED  $id"
  printf '%s\n' "$output"
  refused+=("$id")
done

echo "$pushed pushed, $present already there, ${#refused[@]} refused"

if [ ${#refused[@]} -gt 0 ]; then
  echo "::error::nuget.org refused ${refused[*]}"
  exit 1
fi
