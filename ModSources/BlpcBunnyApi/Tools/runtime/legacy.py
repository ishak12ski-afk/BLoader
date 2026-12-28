"""Desktop adapters for the four single-script MIT examples in Bunny Loader samples/."""

from hashlib import sha256


# SHA-256 of content/main.js after normalizing UTF-8 BOM, newlines and outer whitespace.
# Never evaluate JavaScript or copy source code supplied by a v2 package into the build.
_ADAPTERS = {
    "dobrodedano": (
        "b6e41329366293c674c5e6d66e91c7c1552875c3af001e7727978dc7b738c6e9",
        """public sealed class DoubleDamage : GlobalItem
{
    public override void SetDefaults(Item item)
    {
        if (item.damage > 0)
            item.damage *= 2;
    }
}""",
    ),
    "hellomod": (
        "1d526f74c5455ca397f1c95c8085de7a80280fb44be1ca8fad0a06eb66d1075e",
        """public sealed class MinisharkTurbo : GlobalItem
{
    public override void SetDefaults(Item item)
    {
        if (item.type != ItemID.Minishark)
            return;
        item.useTime = item.useAnimation = 4;
        item.shootSpeed = 10f;
    }
}""",
    ),
    "semqueda": (
        "78cff94685456cdb4693b4c8c0c3f24d3b6feca33df685472c73f11a2112aca5",
        """public sealed class NoFallDamage : ModPlayer
{
    public override void PostUpdateEquips() => Player.noFallDmg = true;
}""",
    ),
    "vidacheia": (
        "2a165f1fd2c3f91ee6802a36cfa12d4fc30557cea6331719581fba00d4feeb84",
        """public sealed class FullLife : ModPlayer
{
    public override void PostUpdate()
    {
        if (!Player.dead && Player.statLife < Player.statLifeMax2)
            Player.statLife = Player.statLifeMax2;
    }
}""",
    ),
}
_MIT_HASH = "bd220ccec39551bfd8fe6bbb8201c570b60c80b4342487c4021958f5dc0feb42"


def _verified_text(archive, path, digest):
    try:
        entry = archive.getinfo(str(path))
        if entry.file_size > 16384:
            raise ValueError(f"The Bunny Loader sample file {path} exceeds 16 KiB.")
        text = archive.read(entry).decode("utf-8-sig").replace("\r\n", "\n").replace("\r", "\n").strip()
    except (KeyError, UnicodeDecodeError) as error:
        raise ValueError(f"The Bunny Loader sample needs a UTF-8 file at {path}.") from error
    if sha256(text.encode("utf-8")).hexdigest() != digest:
        raise ValueError(f"The contents of {path} differ from the supported Bunny Loader sample.")
    return text


def prepare_legacy(archive, root, manifest, source):
    mod_id = manifest["id"]
    if mod_id not in _ADAPTERS or (manifest.get("entry") or "main.js") != "main.js":
        raise ValueError("BLPC has no desktop adapter for this Bunny Loader 2 JavaScript mod yet.")
    entry = root / "content/main.js"
    scripts = [name for name in archive.namelist() if name.lower().endswith(".js")]
    if scripts != [str(entry)]:
        raise ValueError("A Bunny Loader 2 sample must contain a single script at content/main.js.")
    expected, adapter = _ADAPTERS[mod_id]
    _verified_text(archive, entry, expected)
    license_text = _verified_text(archive, root / "license.md", _MIT_HASH)
    code = f"""using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace {mod_id};

public sealed class {mod_id} : Mod {{ }}

{adapter}
"""
    (source / f"{mod_id}.cs").write_text(code, encoding="utf-8")
    (source / "license.md").write_text(license_text + "\n", encoding="utf-8")
    return source
