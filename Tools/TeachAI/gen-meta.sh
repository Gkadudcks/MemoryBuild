#!/usr/bin/env bash
# Unity 없이 작업할 때, AI 폴더의 새 파일·폴더에 빠진 .meta 를 만든다. 이미 있는 .meta 는 건드리지 않는다.
# 사용: bash Tools/TeachAI/gen-meta.sh   (레포 루트에서)
set -euo pipefail

cd "$(dirname "$0")/../.."
ROOTS=("Assets/Scripts/AI" "Assets/Tests")

new_guid() { od -An -tx1 -N16 /dev/urandom | tr -d ' \n'; }

# Unity 가 만드는 .meta 와 같은 CRLF 줄바꿈으로 쓴다
write_meta() {
  local meta="$1" body="$2"
  # $(...) 가 끝 줄바꿈을 지우므로 다시 붙인다
  printf '%s\n' "$body" | sed 's/$/\r/' > "$meta"
  echo "만듦: $meta"
}

meta_body() {
  local path="$1" guid
  guid="$(new_guid)"
  if [ -d "$path" ]; then
    printf 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$guid"
    return
  fi
  case "$path" in
    *.cs)
      printf 'fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$guid" ;;
    *.asmdef)
      printf 'fileFormatVersion: 2\nguid: %s\nAssemblyDefinitionImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$guid" ;;
    *)
      printf 'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$guid" ;;
  esac
}

count=0
for root in "${ROOTS[@]}"; do
  [ -e "$root" ] || continue
  while IFS= read -r path; do
    case "$path" in *.meta) continue ;; esac
    if [ ! -e "$path.meta" ]; then
      write_meta "$path.meta" "$(meta_body "$path")"
      count=$((count + 1))
    fi
  done < <(find "$root" | sort)
done
echo "새 .meta: ${count}개"
