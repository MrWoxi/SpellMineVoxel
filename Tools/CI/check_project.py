"""Check tracked SpellMine assets without installing Unity. Run from the repository root."""

import json
import re
import subprocess
import sys
from pathlib import Path


def read(path):
    return Path(path).read_text(encoding="utf-8-sig")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def asset_index():
    # Check the Git file list even locally, so an untracked .meta cannot hide a broken checkout.
    output = subprocess.check_output(["git", "ls-files", "-z", "--", "Assets"])
    files = set(output.decode().split("\0")) - {""}
    folders = {parent.as_posix() for file in files for parent in Path(file).parents}
    guids = {}
    for path in sorted(files):
        if any(part.endswith("~") or part.startswith(".") for part in Path(path).parts):
            continue  # Unity ignores source folders such as Assets/Enemies/Models/Source~.
        if not path.endswith(".meta"):
            require(Path(path).is_file(), f"Missing asset: {path}")
            require(path + ".meta" in files, f"Missing tracked file: {path}.meta")
            continue
        asset = path[:-5]
        require(asset in files or asset in folders, f"Orphaned metadata: {path}")
        match = re.search(r"^guid: ([0-9a-f]{32})$", read(path), re.MULTILINE)
        require(match, f"Invalid or missing GUID in {path}")
        guid = match[1]
        require(guid not in guids, f"Duplicate GUID {guid}: {guids.get(guid)} and {asset}")
        guids[guid] = asset
    print(f"Checked {len(guids)} unique asset and folder GUIDs.")
    return guids


def check_build(guids):
    settings = read("ProjectSettings/EditorBuildSettings.asset")
    scenes = re.findall(r"^  - enabled: 1\n    path: (.+)\n    guid: (.+)$", settings, re.M)
    expected = [f"Assets/Game/Scenes/{name}.unity" for name in ("Menu", "Loading", "SampleScene")]
    require([path for path, _ in scenes] == expected, f"Expected enabled scenes {expected}, got {scenes}")
    for path, guid in scenes:
        require(guids.get(guid) == path, f"Wrong build scene GUID for {path}: {guid}")
        prefabs = re.findall(r"m_SourcePrefab: .*?guid: (\w+)", read(path))
        for ref in prefabs:
            require(ref in guids, f"{path}: unknown source prefab {ref}")
        if path == expected[-1]:
            require("Assets/Game/Prefabs/Chunks/ChunkManager.prefab" in [guids[g] for g in prefabs],
                    f"{path}: missing ChunkManager prefab")
    match = re.search(r"com\.unity\.input\.settings\.actions: .*?guid: (\w+)", settings)
    require(match and match[1] in guids, "Missing input actions reference in EditorBuildSettings")
    actions = json.loads(read(guids[match[1]]))
    player = {action["name"] for group in actions["maps"] if group["name"] == "Player"
              for action in group["actions"]}
    missing = {"Move", "Look", "Jump", "MouseLeft", "Interact"} - player
    require(not missing, f"Missing Player actions: {sorted(missing)}")
    print("Checked build scene order, scene and prefab references, and Player actions.")


def check_ores(guids):
    prefab = "Assets/Game/Prefabs/Chunks/ChunkManager.prefab"
    array = re.search(r"^  ores:\n((?:  - .+\n)+)", read(prefab), re.M)
    require(array, f"{prefab}: OreGenerator.ores is missing or empty")
    refs = re.findall(r"guid: (\w+)", array[1])
    require(len(refs) == len(array[1].splitlines()), f"{prefab}: empty ore reference")
    ore_types = read("Assets/Scripts/Voxel/Blocks/BlockType.cs")
    types = dict(re.findall(r"^\s*(\w+)\s*=\s*(\d+)\s*,", ore_types, re.M))
    configured = set()
    for ref in refs:
        asset = guids.get(ref, "")
        require(asset.startswith("Assets/Game/Ore/") and asset.endswith(".asset"),
                f"{prefab}: invalid ore reference {ref}")
        require(asset not in configured, f"{prefab}: duplicate ore {asset}")
        configured.add(asset)
        fields = dict(re.findall(r"^  (\w+): (-?\d+)$", read(asset), re.M))
        for key in ("BlockType", "SellSize", "FirstCaveFloor", "MinRadius", "MaxRadius", "Chance"):
            require(key in fields, f"{asset}: missing integer {key}")
        require(types.get(Path(asset).stem) == fields["BlockType"],
                f"{asset}: BlockType does not match the C# enum")
        # Invalid settings cause OreGenerator.CreateSnapshot to skip the deposit.
        require(1 <= int(fields["FirstCaveFloor"]) <= 5, f"{asset}: first cave floor outside 1..5")
        require(0 < int(fields["MinRadius"]) <= int(fields["MaxRadius"]), f"{asset}: invalid radii")
        require(int(fields["SellSize"]) > 0 and int(fields["Chance"]) > 0,
                f"{asset}: cell size and chance must be positive")
    expected = {p for p in guids.values() if p.startswith("Assets/Game/Ore/") and p.endswith(".asset")}
    require(not expected - configured, f"{prefab}: unassigned ores: {sorted(expected - configured)}")
    # OreGenerator accepts the contiguous range Coal..Luminite.
    available = {int(types[Path(p).stem]) for p in configured}
    required = set(range(int(types["Coal"]), int(types["Luminite"]) + 1))
    require(available == required, f"{prefab}: inconsistent ore IDs: {sorted(required ^ available)}")
    print(f"Checked {len(configured)} ore assets, generation parameters and BlockType mappings.")


if __name__ == "__main__":
    try:
        index = asset_index()
        check_build(index)
        check_ores(index)
    except (OSError, ValueError, KeyError) as error:
        sys.exit(f"Project check failed: {error}")
