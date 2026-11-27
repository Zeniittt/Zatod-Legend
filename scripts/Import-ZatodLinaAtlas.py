"""Export only Lina's recovered atlas and affine timeline. No frame baking.

Run this before Zatod.Editor.ZatodLinaAtlasImport.Apply in Unity. The original
Crystal PNG and metadata remain untouched; runtime pixels are padded to 4x4.
"""
from pathlib import Path
import argparse
import hashlib
import json
import re
import sys

ROOT = Path(__file__).resolve().parent.parent
REF = ROOT / 'Crystal Legend'
sys.path[:0] = [str(REF / 'recovery_tools'), str(REF / '.recovery-deps')]
from PIL import Image
from hero_animation import action_bounds, load_hero


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity-project', type=Path, default=ROOT / 'Unity')
    args = parser.parse_args()
    project = args.unity_project.resolve()
    source, animation, sprites = load_hero('Lina')
    atlases = json.loads((source / 'atlas.json').read_text())
    if len(atlases) != 1:
        raise ValueError('This pilot supports Lina with one native atlas only.')
    atlas = atlases[0]
    records = {r['name']: r for r in atlas['sprites']}
    target = project / 'Assets/Zatod/Resources/Zatod/Lina'
    target.mkdir(parents=True, exist_ok=True)
    with Image.open(source / 'sprite_sheets/sheet.png') as original:
        padded = Image.new('RGBA', ((original.width + 3) // 4 * 4, (original.height + 3) // 4 * 4))
        padded.paste(original, (0, 0))
        assert padded.crop((0, 0, original.width, original.height)).tobytes() == original.convert('RGBA').tobytes()
        padded.save(target / 'PartsAtlas.png')
    elements = []
    for element in animation['elements']:
        frame = records[element['sprite'] + '.png']['frame']
        x, y, width, height = map(int, re.findall(r'-?\d+', frame['frame']))
        sx, sy, sw, sh = map(int, re.findall(r'-?\d+', frame['sourceColorRect']))
        source_width, source_height = map(int, re.findall(r'-?\d+', frame['sourceSize']))
        assert (width, height) == (sw, sh)
        elements.append(dict(Name=element['name'], X=x, Y=y, Width=width, Height=height,
                             SourceWidth=source_width, SourceHeight=source_height,
                             TrimX=sx, TrimY=sy, Rotated=frame['rotated']))
    actions = []
    for action in animation['actions']:
        bounds = action_bounds(action, sprites, animation['translation_scale_for_atlas_pixels'])
        frames = []
        for frame in action['frames']:
            # A repeated element updates the same native node; its final pose and layer win.
            last = {part[0]: i for i, part in enumerate(frame['elements'])}
            poses = [dict(zip(['Element', 'Alpha', 'A', 'B', 'C', 'D', 'X', 'Y'], [p[0]-1, *p[1:]]))
                     for i, p in enumerate(frame['elements']) if last[p[0]] == i]
            events = [dict(Type=e['type'], Argument=e['argument'], Position=e['position'], Matrix=e['matrix'], Flags=e['flags'])
                      for e in frame['events']]
            frames.append(dict(Poses=poses, Events=events))
        actions.append(dict(Name=action['name'], Fps=action['fps'], MinX=bounds[0], MinY=bounds[1],
                            MaxX=bounds[2], MaxY=bounds[3], Frames=frames))
    result = dict(Version=1, TextureResource='Zatod/Lina/PartsAtlas',
                  TranslationScale=animation['translation_scale_for_atlas_pixels'], PixelsPerUnit=100,
                  Elements=elements, Actions=actions)
    (target / 'AtlasAnimation.txt').write_text(json.dumps(result, ensure_ascii=False, separators=(',', ':')), encoding='utf8')
    # Keep the accepted state names, duration, frame times and audio cues verbatim.
    set_path = target / 'AnimationSet.txt'
    current = json.loads(set_path.read_text())
    assert {c['State'] for c in current['Clips']} == {a['Name'] for a in actions}
    current['AtlasResource'] = 'Zatod/Lina/AtlasAnimation'
    for clip in current['Clips']:
        clip['ClipResource'] = ''
    set_path.write_text(json.dumps(current, ensure_ascii=False, indent=2) + '\n', encoding='utf8')
    report = dict(Source=str(source.relative_to(ROOT)), TextureSize=padded.size, Elements=len(elements),
                  Actions=len(actions), Frames=sum(len(a['Frames']) for a in actions),
                  SourceHashes={str(p.relative_to(ROOT)): hashlib.sha256(p.read_bytes()).hexdigest()
                                for p in [source/'animation.json', source/'atlas.json', source/'sprite_sheets/sheet.png']})
    print(json.dumps(report, indent=2))


if __name__ == '__main__':
    main()
