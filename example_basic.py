"""Port the reviewed subset of Bunny Loader ExampleMod to desktop tModLoader."""

import hashlib
import io
import json
import re
from pathlib import Path
from zipfile import ZipFile


PACKAGE_SHA256 = "108a3b650b0ee7d13a244f35eee49620f090ea2c681f081dd53ef9b6a44b31f6"
MOD_ID = "BLPCExample"
# Only these sources and their textures are used. No nested .bl files or binaries.
CONTENT = (
    "Dusts/Sparkle", "Items/ExampleItem",
    "Items/Weapons/ExampleSword", "Items/Weapons/Melee/ExampleMeleeWeapon",
    "Items/Weapons/ExampleMagicWeapon", "Items/Weapons/ExampleMinigun",
    "Items/Weapons/ExampleShotgun", "Items/Weapons/ExampleDualUseWeapon",
    "Items/Weapons/ExampleShootingSword", "Items/Weapons/ExampleStaff",
    "Projectiles/SparklingBall", "Items/Weapons/ExampleSpear", "Projectiles/ExampleSpearProjectile",
    "Items/Armor/ExampleHelmet", "Items/Armor/ExampleBreastplate", "Items/Armor/ExampleLeggings",
    "Items/Accessories/ExampleWings", "Items/Accessories/ExampleShield",
    "Items/Placeable/Furniture/ExampleWorkbench", "Tiles/Furniture/ExampleWorkbench",
    "Items/Tools/ExampleHamaxe", "Items/Tools/ExampleFishingRod", "Projectiles/ExampleBobber",
    "Items/Tools/ExamplePickaxe", "EmoteBubbles/ExamplePickaxeEmote",
    "Items/Consumables/ExampleMultiUseItem", "Items/Consumables/ExampleFoodItem",
    "Items/Ammo/ExampleBullet", "Projectiles/ExampleBullet",
)
EXTRA_TEXTURES = (
    "Items/Armor/ExampleHelmet_Head", "Items/Armor/ExampleBreastplate_Body",
    "Items/Armor/ExampleLeggings_Legs", "Items/Accessories/ExampleWings_Wings",
    "Items/Accessories/ExampleShield_Shield", "Tiles/Furniture/ExampleWorkbench_Highlight",
)


def adapt(name, code):
    # Use a distinct ID to avoid collisions with the original Workshop mod.
    code = code.replace("ExampleMod", MOD_ID)
    if name == "Tiles/Furniture/ExampleWorkbench":
        code = code.replace("TileID.Sets.RoomNeeds.CountsAsTable[Type] = true;",
                            "AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTable);")
    elif name == "Items/Accessories/ExampleShield":
        for stat, kind in [("melee", "Melee"), ("ranged", "Ranged"), ("magic", "Magic"), ("minion", "Summon")]:
            code = code.replace(f"player.{stat}Damage", f"player.GetDamage(DamageClass.{kind})")
    elif name == "Projectiles/ExampleBullet":
        # The 1.4.5 drawing hook takes a player. Use normal rendering on 1.4.4.
        code = code[:code.index("    public override bool PreDraw(")] + code[code.index("    public override void OnKill("):]
    elif name == "Items/Tools/ExamplePickaxe":
        code = code.replace("DustType<ExampleCustomDrawDust>", "DustType<Sparkle>")
    return code


def item_localization(archive, lang):
    prefix = f"Localization/{lang}_Mods.ExampleMod"
    texts = [archive.read(prefix + suffix).decode("utf-8-sig").replace("\r\n", "\n")
             for suffix in (".hjson", ".Items.hjson")]
    ru = lang == "ru-RU"
    bench = "Пример верстака" if ru else "Example Workbench"
    blocks = [f'ExampleWorkbench: {{ DisplayName: "{bench}" }}',
              'ExampleFoodItem: { DisplayName: "' + ('Пример еды' if ru else 'Example Food') + '" }']
    for path in CONTENT:
        if not path.startswith("Items/"):
            continue
        name = path.split("/")[-1]
        if name in ("ExampleWorkbench", "ExampleFoodItem"):
            continue
        pattern = rf"(?ms)^([ \t]*)({name}:\s*\{{.*?^\1\}})"
        for source in texts:
            block = re.search(pattern, source)
            if block:
                blocks.append(block[2])
                break
        else:
            raise ValueError(f"No {lang} text for {name}")
    return 'Items: {\n' + '\n'.join(blocks) + '\n}\nTiles.ExampleWorkbench.MapEntry: ' + bench + '\n'


def prepare_example(package, staging):
    if package.stat().st_size != 7961743:
        raise ValueError("Expected the reviewed ExampleMod.bl 0.43.1 package.")
    data = package.read_bytes()
    if hashlib.sha256(data).hexdigest() != PACKAGE_SHA256:
        raise ValueError("ExampleMod.bl has changed. Review it before updating the port.")
    source = staging / "source" / MOD_ID
    source.mkdir(parents=True)
    with ZipFile(io.BytesIO(data)) as archive:
        manifest = json.loads(archive.read("manifest.json"))
        for name in ("icon.png", "license.md"):
            (source / name).write_bytes(archive.read(name))
        (source / f"{MOD_ID}.cs").write_text(adapt("main", archive.read("ExampleMod.cs").decode()), encoding="utf-8")
        for stem in CONTENT + EXTRA_TEXTURES:
            name = f"Content/{stem}"
            (source / name).parent.mkdir(parents=True, exist_ok=True)
            (source / (name + ".png")).write_bytes(archive.read(name + ".png"))
            if stem in CONTENT:
                code = adapt(stem, archive.read(name + ".cs").decode("utf-8-sig"))
                (source / (name + ".cs")).write_text(code, encoding="utf-8")
        (source / "Localization").mkdir()
        for lang in ("en-US", "ru-RU"):
            path = source / "Localization" / f"{lang}_Mods.{MOD_ID}.hjson"
            path.write_text(item_localization(archive, lang), encoding="utf-8")
    (source / "Starter.cs").write_bytes((Path(__file__).parent / "example" / "Starter.cs").read_bytes())
    (source / "build.txt").write_text(
        "displayName = BLPC - Example Mod (Basic)\nauthor = tModLoader Team, Potato, BLPC\n"
        f"version = {manifest['version']}\n", encoding="utf-8")
    (source / "description.txt").write_text(
        "PC subset of Bunny Loader ExampleMod. New characters get a sword, wings, materials and a workbench.\n"
        "Часть ExampleMod для ПК. Создайте нового персонажа или введите /blpc в одиночном мире.", encoding="utf-8")
    return source
