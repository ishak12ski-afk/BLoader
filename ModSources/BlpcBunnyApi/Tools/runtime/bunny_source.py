"""Adapt known Bunny v3 C# forms before tModLoader compiles the sources.

This is a lexical adapter. Keep unknown APIs visible to the compiler instead of
silently dropping hook bodies or substituting fake game state.
"""
import re


_TOKEN = re.compile(r'''//|/\*|["'@$]|(?m:^[ \t]*\#)''')
_QUOTE = re.compile(r'''(\$+@?|@\$?)?("""+|"|')''')


def _mask(text, interpolations=None):
    """Hide literals, comments and directive lines without changing offsets."""
    def end_token(start, depth=0):
        if depth > 64:
            return len(text)
        if text.startswith('//', start) or text[start] in ' \t#':
            end = text.find('\n', start)
            return len(text) if end < 0 else end
        if text.startswith('/*', start):
            end = text.find('*/', start + 2)
            return len(text) if end < 0 else end + 2
        match = _QUOTE.match(text, start)
        if not match:
            return None
        prefix, quote = match[1] or '', match[2]
        pos = match.end()
        if len(quote) >= 3:
            end = text.find(quote, pos)
            return len(text) if end < 0 else end + len(quote)
        verbatim, interpolated = '@' in prefix, '$' in prefix
        braces = 0
        while pos < len(text):
            if braces:
                if text[pos] in '"\'@$/' and (end := end_token(pos, depth + 1)) is not None:
                    pos = end
                    continue
                if text[pos] == '{':
                    braces += 1
                elif text[pos] == '}':
                    braces -= 1
                    if braces == 0 and interpolations is not None and depth == 0:
                        interpolations.append((expression, pos))
            elif not verbatim and text[pos] == '\\':
                pos += 2
                continue
            elif verbatim and text.startswith('""', pos):
                pos += 2
                continue
            elif text[pos] == quote:
                return pos + 1
            elif interpolated and text.startswith('{{', pos):
                pos += 2
                continue
            elif interpolated and text[pos] == '{':
                expression = pos + 1
                braces = 1
            pos += 1
        return len(text)

    pos = previous = 0
    pieces = []
    while token := _TOKEN.search(text, pos):
        start = token.start()
        end = end_token(start)
        if end is None:
            pos = start + 1
            continue
        pieces.append(text[previous:start])
        pieces.append(re.sub(r'[^\r\n]+', lambda m: '\0' * len(m[0]), text[start:end]))
        previous = pos = end
    pieces.append(text[previous:])
    return ''.join(pieces)


def _apply(text, edits):
    chunks, pos = [], 0
    for start, end, value in sorted(edits):
        if start < pos:
            raise ValueError('Overlapping Bunny source transformations')
        chunks.extend((text[pos:start], value))
        pos = end
    chunks.append(text[pos:])
    return ''.join(chunks)


def _replacements(code, rules, offset=0):
    for pattern, replacement in rules:
        for found in re.finditer(pattern, code):
            yield offset + found.start(), offset + found.end(), found.expand(replacement)


_CLASS = re.compile(r'\bclass\s+\w+\s*:\s*((?:global::)?(?:Terraria\.ModLoader\.)?(\w+))\b[^{};\0]*\{')
_HOOK = re.compile(r'\boverride\s+\w+\??\s+(\w+)\s*\(([^(){}\0;]*)\)\s*(\{|=>)')
_ITEM_HOOKS = {'OnSpawn', 'Update', 'PostUpdate', 'GrabRange', 'GrabStyle', 'CanPickup',
               'OnPickup', 'PreDrawInWorld', 'PostDrawInWorld', 'CanStackInWorld'}
_DAMAGE = {'melee': 'Melee', 'ranged': 'Ranged', 'magic': 'Magic', 'minion': 'Summon'}


def _methods(code):
    """Find overrides only in their immediate containing class."""
    stack, closes = [], {}
    classes = {m.end() - 1: m for m in _CLASS.finditer(code)}
    for brace in re.finditer('[{}]', code):
        if brace[0] == '{':
            stack.append(brace.start())
        elif stack:
            closes[stack.pop()] = brace.start()
    stack.clear()
    ends = sorted(closes.items())
    idx = 0
    for hook in _HOOK.finditer(code):
        while idx < len(ends) and ends[idx][0] < hook.start():
            opening, closing = ends[idx]
            while stack and stack[-1][1] < opening:
                stack.pop()
            stack.append((opening, closing))
            idx += 1
        while stack and stack[-1][1] < hook.start():
            stack.pop()
        if not stack or stack[-1][0] not in classes:
            continue
        stop = (closes.get(hook.end() - 1, -1) if hook[3] == '{'
                else code.find(';', hook.end(), stack[-1][1]))
        if hook.end() <= stop <= stack[-1][1]:
            yield classes[stack[-1][0]], hook, stop


def _drawing(base, name, args, body, raw, offset):
    params = [p.strip() for p in args.split(',')]
    index = int(base == 'GlobalProjectile')
    if len(params) != index + (1 if name == 'PreDrawExtras' else 2):
        return args, []
    if index and not re.fullmatch(r'Projectile\s+\w+', params[0]):
        return args, []
    match = re.fullmatch(r'Player\s+(\w+)', params[index])
    if not match:
        return args, []
    player = match[1]
    if name != 'PreDrawExtras':
        kind = r'ref\s+Color' if name == 'PreDraw' else 'Color'
        if not re.fullmatch(kind + r'\s+\w+', params[-1]):
            return args, []
    if index:
        projectile = params[0].split()[-1]
        rules = [(rf'\bbase\.{name}\(\s*{projectile}\s*,\s*{player}\b', f'base.{name}({projectile}')]
    else:
        rules = [
            (rf'\b{player}\.GetArmPosition\(\)', 'Main.GetPlayerArmPosition(Projectile)'),
            (rf'\bProjectile\.FillWhipControlPoints\(\s*Projectile\s*,\s*(\w+)\s*,\s*{player}\s*\)',
             r'Projectile.FillWhipControlPoints(Projectile, \1)'),
            (rf'\bbase\.{name}\(\s*{player}\b\s*(?:,\s*)?', f'base.{name}('),
        ]
    if name != 'PreDrawExtras':
        shot = projectile if index else 'Projectile'
        rules.append((rf'\b{shot}\.GetDefaultDrawData\(\s*{player}\s*,', f'global::Terraria.BunnyMovement.DefaultDraw({shot},'))
    changes = list(_replacements(body, rules))
    remaining = _apply(body, changes)
    # Preserve the signature if we cannot map a use of the mobile player argument.
    if re.search(rf'\b{player}\b', remaining) or re.search(r'\$@?"', raw):
        return args, []
    del params[index]
    return ', '.join(params), [(offset + a, offset + b, value) for a, b, value in changes]


def _hooks(text, code):
    edits = []
    dialogue_classes = set()
    for declaration, hook, end in _methods(code):
        base = declaration[2]
        name, args, style = hook.groups()
        start = hook.end()
        body, raw = code[start:end], text[start:end]
        replacement = args
        if (base in ('ModNPC', 'GlobalNPC') and declaration not in dialogue_classes
                and name in ('RegisterChatButtons', 'OnChatButtonClicked', 'PreChatButtonClicked')
                and re.search(r'\bNPCInteraction(?:List)?\b', args)):
            dialogue_classes.add(declaration)
            bridge = 'DialogueNPC' if base == 'ModNPC' else 'DialogueGlobalNPC'
            edits.append((*declaration.span(1), 'global::BunnyLoader.Interop.' + bridge))
        elif base == 'ModTile' and name == 'SetStaticDefaults':
            edits.extend(_replacements(body, [(
                r'\bTileID\.Sets\.RoomNeeds\.(CountsAs(?:Chair|Door|Torch|Table))\s*\[\s*Type\s*\]\s*=\s*true\s*;',
                r'AddToArray(ref TileID.Sets.RoomNeeds.\1);')], start))
        elif base == 'ModNPC' and name == 'SpawnChance':
            if spawn := re.fullmatch(r'\s*NPC\.Spawner\s+(\w+)\s*', args):
                replacement = args.replace('NPC.Spawner', 'NPCSpawnInfo')
                edits.extend(_replacements(body, [
                    (rf'(?<![\w.]){spawn[1]}\.(GroundTileY|SpawnWallType)\b',
                     rf'global::BunnyLoader.Interop.DesktopCatalog.\1({spawn[1]})')], start))
        elif base in ('ModProjectile', 'GlobalProjectile') and name in ('PreDraw', 'PostDraw', 'PreDrawExtras'):
            replacement, changes = _drawing(base, name, args, body, raw, start)
            edits.extend(changes)
        elif base in ('ModItem', 'GlobalItem') and name in _ITEM_HOOKS:
            if base == 'GlobalItem':
                replacement = re.sub(r'\bWorldItem\b', 'Item', args)
            elif first := re.match(r'\s*WorldItem\s+(\w+)\s*(?:,\s*|$)', args):
                variable = first[1]
                if not re.search(rf'\bbase\.{name}\s*\(', body):
                    if not re.search(rf'\b{variable}\b', raw):
                        replacement = args[first.end():]
                    elif style == '{' and variable != 'Item':
                        replacement = args[first.end():]
                        edits.append((start, start, f' var {variable} = this.Item;'))
                    elif style == '=>' and not re.search(r'\$@?"', raw):
                        replacement = args[first.end():]
                        edits.extend(_replacements(body, [(rf'(?<![\w.]){variable}\b', 'this.Item')], start))
                    if replacement != args:
                        replacement = re.sub(r'\bWorldItem\b', 'Item', replacement)
        if replacement != args:
            edits.append((*hook.span(2), replacement))
        players = set(re.findall(r'\bPlayer\s+(\w+)\b', replacement))
        if base == 'ModPlayer':
            players.add('Player')
        for m in re.finditer(r'(?<![\w.])(\w+)\.(melee|ranged|magic|minion)Damage(?=\s*[+-]=)', body):
            if m[1] in players:
                edits.append((start + m.start(), start + m.end(),
                              f'{m[1]}.GetDamage(global::Terraria.ModLoader.DamageClass.{_DAMAGE[m[2]]})'))
    return _apply(text, edits) if edits else text


_JUMP_FLAGS = {'hasJumpOption': 'Enabled', 'canJumpAgain': 'Available', 'isPerformingJump': 'Active'}
_JUMPS = {'Cloud': 'CloudInABottle', 'Sandstorm': 'SandstormInABottle', 'Blizzard': 'BlizzardInABottle',
          'Fart': 'FartInAJar', 'Sail': 'TsunamiInABottle', 'Unicorn': 'UnicornMount', 'Santank': 'SantankMount',
          'WallOfFleshGoat': 'GoatMount', 'Basilisk': 'BasiliskMount'}
_JUMP_PATTERN = re.compile(r'\.(' + '|'.join(_JUMP_FLAGS) + ')_(' + '|'.join(_JUMPS) + r')\b')


def _jump_edits(code, offset=0):
    for match in _JUMP_PATTERN.finditer(code):
        yield (offset + match.start(), offset + match.end(),
               f'.BunnyJump{_JUMP_FLAGS[match[1]]}(Terraria.ModLoader.ExtraJump.{_JUMPS[match[2]]})')


_RULES = [
    (r'(?<![\w.:])(?:global::)?(?:Terraria\.)?Main\.CalculateDamagePlayersTake\(', 'global::BunnyLoader.Interop.DesktopEntities.MainCalculateDamagePlayersTake('),
    (r'\.statDefense\s*=\s*(-?\d+|\w+)\s*;', r'.statDefense = new global::Terraria.Player.DefenseStat() + \1;'),
    (r'(?<![\w.:])(?:global::)?(?:Terraria\.)?Main\.DoUpdate_WhilePaused\(\)', 'global::Terraria.BunnyMovement.UpdatePaused()'),
    (r'\.RefreshDoubleJumps\(\)', '.RefreshExtraJumps()'),
    (r'\.CancelAllJumpVisualEffects\(\s*false\s*\)', '.StopExtraJumpInProgress()'),
    (r'\.Hurt\(([\w.]+,\s*[\w.]+,\s*-?\w+,\s*(?:true|false),\s*(?:true|false)),\s*false,\s*(-?\d+),\s*(true|false)\)',
     r'.Hurt(\1, \2, \3)'),
    (r'\b(\w+(?:\.\w+)*Source)\.Pointer\s*(!=|==)\s*(?:System\.)?IntPtr\.Zero\b', r'\1 \2 null'),
    (r'(?<![\w.:])(?:global::)?(?:Terraria\.ID\.)?BuffID\.Sets\.BuffTextHandlers\b',
     'global::BunnyLoader.Interop.DesktopUI.BuffTextHandlers'),
    (r'(?<![\w.:])(?:global::)?(?:Terraria\.ID\.)?NPCID\.Sets\.(NPCPortraits(?:CloseUpOffsets|FullBodyRetroOffsets)?|BasicPortrait)\b',
     r'global::BunnyLoader.Interop.DesktopCatalog.\1'),
    (r'(?<![\w.:])(?:global::)?(?:Terraria\.ModLoader\.)?NPCShopDatabase\.(OpenShop|GetShop)\s*\(',
     r'global::BunnyLoader.Interop.DesktopInteractions.\1('),
    (r'\bMicrosoft\.Xna\.Framework\.Graphics\.Color\b', 'Microsoft.Xna.Framework.Color'),
    (r'\bTerraria\.Graphics\.CameraModifiers\.IModCameraModifier\b', 'Terraria.Graphics.CameraModifiers.ICameraModifier'),
    (r'\bTerraria\.Graphics\.Renderers\.IModParticle\b', 'Terraria.Graphics.Renderers.IParticle'),
    (r'\bTerraria\.(BlockType|SlopeType)\b', r'Terraria.ID.\1'),
    (r'\bMain\.IsJourneyMode\b(?!\s*\()', 'Main.GameModeInfo.IsJourneyMode'),
    (r'\bProjectileAudioTracker\.New\s*\(\s*(\w+)\s*\)', r'new ProjectileAudioTracker(\1)'),
    (r'\bforeach\s*\(\s*WorldItem\s+(\w+)\s+in\s+Main\.(item|ActiveItems)\s*\)', r'foreach (Item \1 in Main.\2)'),
    (r'\bnew\s+BunnyLoader\.Interop\.GameList\(GenVars\.StatuesWithTraps\.Pointer\)\.Add\(', 'GenVars.StatuesWithTraps.Add('),
    (r'\bnew\s+BunnyLoader\.Interop\.GameDictionary\(NPCID\.Sets\.RespawnEnemyID\)\.Set<int,\s*int>\('
     r'Type,\s*(ModContent\.NPCType<[\w.]+>\(\))\)', r'NPCID.Sets.RespawnEnemyID[Type] = \1'),
    (r'\b(?:BunnyLoader\.Interop\.)?GameInterop\.IsInstance\(\s*(\w+)\.Pointer\s*,\s*(EntitySource_\w+)\.Class\s*\)',
     r'(\1 is \2)'),
    (r'\b(EntitySource_\w+)\.Is\(\s*new\s+(?:BunnyLoader\.Interop\.)?GameObject\((\w+)\.Pointer\)\s*\)', r'(\2 is \1)'),
    (r'\b(EntitySource_\w+)\.Is\(\s*(\w+)\s*\)', r'(\2 is \1)'),
    (r'\bnew\s+(EntitySource_\w+)\((\w+)\.Pointer\)', r'((\1)\2)'),
    (r'(?<![\w.:])((?:Terraria\.)?Main\.(?:player|npc|projectile|item|chest)\[[\w.]+\])\.IsNull\b', r'(\1 is null)'),
]

_PARENT = r'\(\(EntitySource_Parent\)(\w+)\)\.Entity'
_ENTITY_RULES = [
    (rf'\b(NPC|Projectile|Player)\.Is\({_PARENT}\)', r'(((EntitySource_Parent)\2).Entity is \1)'),
    (rf'\bnew\s+(NPC|Projectile|Player)\({_PARENT}\.Pointer\)', r'((\1)((EntitySource_Parent)\2).Entity)'),
    (r'\b(\w+)\.Entity\.Pointer\s*(!=|==)\s*(\w+)\.Pointer\b', r'\1.Entity \2 \3'),
]


def adapt_source(text: str) -> str:
    """Translate recognized mobile hooks and member accesses in C# source."""
    if not isinstance(text, str):
        raise TypeError('Expected C# source text')
    code = _mask(text)
    if not re.search(r'\b(?:Terraria|BunnyLoader|Microsoft\.Xna\.Framework)\b', code):
        return text
    result = _hooks(text, code)
    if result is not text:
        code = _mask(result)
    edits = list(_replacements(code, _RULES))
    if _JUMP_PATTERN.search(result):
        expressions = []
        masked = _mask(result, expressions)
        edits.extend(_jump_edits(masked))
        for start, end in expressions:
            edits.extend(_jump_edits(_mask(result[start:end]), start))
    # Bunny exposes Color from Graphics. Files using only that namespace need
    # a local alias on desktop, even when the type never appears fully qualified.
    graphics = re.search(r'(?m)^[ \t]*(?:global\s+)?using\s+Microsoft\.Xna\.Framework\.Graphics\s*;', code)
    if (graphics and re.search(r'(?<![\w.])Color\b', code)
            and not re.search(r'\busing\s+(?:Microsoft\.Xna\.Framework\s*;|Color\s*=)|\b(?:class|struct|enum)\s+Color\b', code)):
        edits.append((graphics.end(), graphics.end(), ' using Color = Microsoft.Xna.Framework.Color;'))
    if edits:
        result = _apply(result, edits)
        code = _mask(result)
    if 'EntitySource_' in code:
        edits = list(_replacements(code, _ENTITY_RULES))
        fields = set(re.findall(r'\b(?:private|internal|public)\s+(?:static\s+)?(?:Player|NPC|Projectile)\s+(\w+)\s*;', code))
        for match in re.finditer(r'(?<![\w.])(\w+)\.IsNull\b', code):
            if match[1] in fields:
                edits.append((*match.span(), f'({match[1]} is null)'))
        result = _apply(result, edits)
    return result
