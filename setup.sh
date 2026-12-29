#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
mode=${1:-build}
case "$mode" in build|install|test) ;; *) echo "bash setup.sh [test|build|install]";exit 1;; esac
dotnet run --project tests/Test.csproj -c Release
if [[ "$mode" == test ]]; then exit 0;fi
managed="$HOME/Servers/scpsl/SCPSL_Data/Managed"
for f in LabApi Assembly-CSharp UnityEngine.CoreModule; do
  [[ -f "$managed/$f.dll" ]] || { echo "Missing $managed/$f.dll";exit 1; }
done
dotnet build ManualSpawn.csproj -c Release
dll=bin/Release/net48/ManualSpawn.dll
test -s "$dll"
if [[ "$mode" != install ]];then echo "OK. Stop LocalAdmin with exit and run bash setup.sh install";exit 0;fi
root="$HOME/.config/SCP Secret Laboratory/LabAPI/plugins"
test -d "$root"
for path in "$root"/{7777,global}/{DynamicSpawn,Lobby}.dll "$root/global/ManualSpawn.dll"; do
  [[ ! -f "$path" ]] || { echo "Check conflicting plugin: $path";exit 1; }
done
if ss -H -lun 'sport = :7777' | grep -q .;then echo "Port 7777 in use. Stop LocalAdmin first.";exit 1;fi
owner="$HOME/.config/SCP Secret Laboratory/LabAPI/configs/7777/ManualSpawn/owner.txt"
if [[ ! -f "$owner" ]]; then
    read -rp 'SteamID64 (17 digits): ' id
    [[ "$id" =~ ^[0-9]{17}$ ]] || { echo "Invalid SteamID64"; exit 1; }
    mkdir -p "$(dirname "$owner")"
    (umask 077; printf '%s\n' "$id" > "$owner")
fi
[[ "$(cat "$owner")" =~ ^[0-9]{17}$ ]] || { echo "Check $owner";exit 1; }
dest="$root/7777/ManualSpawn.dll"
mkdir -p "$root/7777"
if [[ -e "$dest" ]];then mkdir -p backups; cp -p "$dest" "backups/ManualSpawn-$(date +%s).dll";fi
install -m 644 "$dll" "$dest"
echo "Installed: $dest"
