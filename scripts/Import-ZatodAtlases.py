"""Convert the existing runtime animation sets to native part-atlas timelines.

Reads tracked, extracted Crystal FCA inputs. No archive download, frame baking,
config balance change or deletion. Run ZatodAtlasImport.Apply in Unity afterward.
"""
from pathlib import Path
import argparse
import hashlib
import json
import math
import plistlib
import re
import struct
import sys
import zipfile
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parent.parent
REF = ROOT / 'Crystal Legend'
sys.path[:0] = [str(REF/'recovery_tools'), str(REF/'.recovery-deps')]
from PIL import Image
from assets import pvr_image
from hero_animation import ChaReader, encode_cha, action_bounds, decode_atlas

BUILDINGS = {'eff_UI_Main_Pve', 'eff_UI_Main_Guild', 'eff_UI_Main_Pvp',
             'eff_UI_Main_fancytower', 'eff_UI_Main_Pvp_fort'}


def inputs(resource):
    original = REF/'recovered/heroes'/resource/'original'
    if (original/'cha').is_file():
        return {p.name: p.read_bytes() for p in original.iterdir() if p.is_file() and p.suffix != '.meta'}, original
    roots = [REF/'recovered/downloads/aab_1.1.100312/patch/pfca', REF/'recovered/assets/install_time_pack/remake/pfca']
    if resource in BUILDINGS:
        roots.reverse()
    for base in roots:
        matches = list(base.rglob(resource+'.fca'))
        if len(matches) > 1:
            raise ValueError('Ambiguous native input: '+resource)
        if matches:
            with zipfile.ZipFile(matches[0]) as archive:
                return {n: archive.read(n) for n in archive.namelist() if not n.endswith('/')}, matches[0]
    raise FileNotFoundError('Missing extracted native input: '+resource)


def export(project, path):
    resource = path.parent.name
    if json.loads(path.read_text(encoding='utf-8')).get('NativeAuthoring'):
        return import_new_resource(project,resource)
    manifest_path=project/'Assets/Zatod/Art/Imported'/resource/'bake-manifest.txt'
    if not manifest_path.is_file():
        manifest_path=ROOT/'Legacy Animation Bake/Imported'/resource/'bake-manifest.txt'
    manifest = json.loads(manifest_path.read_text())
    native = manifest.get('SourceArtResource', resource)
    files, source = inputs(native)
    animation = ChaReader(files['cha']).parse()
    assert encode_cha(animation) == files['cha'], native
    plists = sorted((n for n in files if n == 'plist' or re.fullmatch(r'\d+\.plist', n)),
                    key=lambda n: 0 if n == 'plist' else int(n.split('.')[0]))
    pages, records = [], {}
    for name in plists:
        index = 0 if name == 'plist' else int(name.split('.')[0])
        image, _ = pvr_image(files['sheet.pvr' if index == 0 else f'sheet{index}.pvr'])
        plist = plistlib.loads(files[name])
        # Validate rect, trim, rotation and source restoration against the native atlas.
        decoded, _ = decode_atlas(plist, image)
        for key, frame in plist['frames'].items():
            if key in records:
                raise ValueError('Duplicate native sprite: '+key)
            records[key] = (len(pages), frame)
        for sprite in decoded.values():
            sprite.close()
        pages.append(image)
    if not pages:
        raise ValueError('No atlas pages: '+native)
    # Existing runtime containers all have one page; preserve their exact layout.
    # For a multi-page source, merge pages without resampling or changing layer order.
    offsets, x, y, row_height = [], 0, 0, 0
    for page in pages:
        if page.width > 4096 or page.height > 4096:
            raise ValueError('Native page exceeds supported atlas limit: '+native)
        if x+page.width > 4096:
            x=0;y+=row_height+4;row_height=0
        offsets.append((x,y));x+=page.width+4;row_height=max(row_height,page.height)
    width=max(o[0]+p.width for o,p in zip(offsets,pages))
    height=max(o[1]+p.height for o,p in zip(offsets,pages))
    if height > 4096:
        raise ValueError('Merged atlas exceeds 4096: '+native)
    atlas=Image.new('RGBA',((width+3)//4*4,(height+3)//4*4))
    for offset,page in zip(offsets,pages):
        atlas.paste(page,offset)
        assert atlas.crop((offset[0],offset[1],offset[0]+page.width,offset[1]+page.height)).tobytes()==page.tobytes()
        page.close()
    replacements={p['From']:p['To'] for p in manifest.get('ComponentReplacements',[])}
    by_name={e['name']:e for e in animation['elements']}
    elements=[];sizes={}
    for element in animation['elements']:
        replacement=by_name.get(replacements.get(element['name']),element)
        page,frame=records[replacement['sprite']+'.png']
        px,py,w,h=map(int,re.findall(r'-?\d+',frame['frame']))
        sx,sy,tw,th=map(int,re.findall(r'-?\d+',frame['sourceColorRect']))
        sw,sh=map(int,re.findall(r'-?\d+',frame['sourceSize']))
        assert (w,h)==(tw,th)
        elements.append(dict(Name=element['name'],X=px+offsets[page][0],Y=py+offsets[page][1],
                             Width=w,Height=h,SourceWidth=sw,SourceHeight=sh,TrimX=sx,TrimY=sy,Rotated=bool(frame['rotated'])))
        sizes[element['id']]=SimpleNamespace(width=sw,height=sh,size=(sw,sh))
    canonical={}
    for a in animation['actions']:
        if a['name'] in canonical and a!=canonical[a['name']]:
            raise ValueError('Conflicting native actions: '+resource+'/'+a['name'])
        canonical[a['name']]=a
    current=json.loads(path.read_text())
    actions=[]
    for clip in current['Clips']:
        action=canonical[clip['State']]
        if len(action['frames'])!=len(clip['SourceFrames']):
            raise ValueError('Frame count differs from accepted clip: '+resource+'/'+clip['State'])
        if abs(len(action['frames'])/action['fps']-clip['SourceDurationSeconds'])>1e-4:
            raise ValueError('Duration differs from accepted clip: '+resource+'/'+clip['State'])
        bounds=action_bounds(action,sizes,animation['translation_scale_for_atlas_pixels'])
        frames=[]
        for frame in action['frames']:
            last={p[0]:i for i,p in enumerate(frame['elements'])}
            poses=[dict(zip(['Element','Alpha','A','B','C','D','X','Y'],[p[0]-1,*p[1:]]))
                   for i,p in enumerate(frame['elements']) if last[p[0]]==i]
            events=[dict(Type=e['type'],Argument=e['argument'],Position=e['position'],Matrix=e['matrix'],Flags=e['flags']) for e in frame['events']]
            frames.append(dict(Poses=poses,Events=events))
        actions.append(dict(Name=action['name'],Fps=action['fps'],MinX=bounds[0],MinY=bounds[1],MaxX=bounds[2],MaxY=bounds[3],Frames=frames))
    data=dict(Version=1,TextureResource='Zatod/'+resource+'/PartsAtlas',TranslationScale=animation['translation_scale_for_atlas_pixels'],
              PixelsPerUnit=100,CanvasScale=manifest.get('BakeScale',1),Elements=elements,Actions=actions)
    atlas.save(path.parent/'PartsAtlas.png');atlas.close()
    (path.parent/'AtlasAnimation.txt').write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')),encoding='utf8')
    current['AtlasResource']='Zatod/'+resource+'/AtlasAnimation'
    for clip in current['Clips']:
        clip['ClipResource']=''
    path.write_text(json.dumps(current,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
    old_sheets=[project/s['Path'] for s in manifest['Sheets']]
    old_sheets=[p if p.is_file() else ROOT/'Legacy Animation Bake/Imported'/resource/p.name for p in old_sheets]
    old_pixels=0
    for p in old_sheets:
        with p.open('rb') as stream:
            header=stream.read(24);w,h=struct.unpack('>II',header[16:24]);old_pixels+=w*h
    return dict(Resource=resource,Source=str(source.relative_to(ROOT)),ChaSha256=hashlib.sha256(files['cha']).hexdigest(),
                NativePages=len(pages),Actions=len(actions),Frames=sum(len(a['Frames']) for a in actions),
                OldSheets=len(old_sheets),OldPixels=old_pixels,NewPixels=((width+3)//4*4)*((height+3)//4*4),
                AtlasBytes=(path.parent/'PartsAtlas.png').stat().st_size,TimelineBytes=(path.parent/'AtlasAnimation.txt').stat().st_size,
                ComponentReplacements=manifest.get('ComponentReplacements',[]))



def import_new_resource(project, resource):
    """Author a new native atlas set without a legacy frame-bake dependency."""
    files, source = inputs(resource)
    animation = ChaReader(files['cha']).parse()
    # resource_manager.lua selects cha_ui_scale=.78/1.5625 for eff_UI,
    # versus cha_scale=.157/1.5625 for combat art; native atlas pixels are 2x.
    translation_scale = (.78 / 1.5625) * 2 if resource.startswith('eff_UI') else animation['translation_scale_for_atlas_pixels']
    assert encode_cha(animation) == files['cha']
    names = sorted((n for n in files if n == 'plist' or re.fullmatch(r'\d+\.plist', n)), key=lambda n: 0 if n == 'plist' else int(n.split('.')[0]))
    pages, records, sprites = [], {}, {}
    for name in names:
        index = 0 if name == 'plist' else int(name.split('.')[0])
        image, _ = pvr_image(files['sheet.pvr' if index == 0 else f'sheet{index}.pvr'])
        table = plistlib.loads(files[name])
        decoded, _ = decode_atlas(table, image)
        for key, record in table['frames'].items():
            if key in records: raise ValueError('Duplicate native sprite: '+key)
            records[key] = (len(pages), record)
            sprites[key] = decoded[key]
        pages.append(image)
    offsets, x, y, row_h = [], 0, 0, 0
    for page in pages:
        if x+page.width > 4096: x=0;y+=row_h+4;row_h=0
        offsets.append((x,y));x+=page.width+4;row_h=max(row_h,page.height)
    width=(max(o[0]+p.width for o,p in zip(offsets,pages))+3)//4*4
    height=(max(o[1]+p.height for o,p in zip(offsets,pages))+3)//4*4
    if width>4096 or height>4096: raise ValueError('Native atlas exceeds4096: '+resource)
    atlas=Image.new('RGBA',(width,height))
    for offset,page in zip(offsets,pages): atlas.paste(page,offset)
    elements=[];sizes={}
    for e in animation['elements']:
        page,record=records[e['sprite']+'.png']
        px,py,w,h=map(int,re.findall(r'-?\d+',record['frame']))
        sx,sy,tw,th=map(int,re.findall(r'-?\d+',record['sourceColorRect']))
        sw,sh=map(int,re.findall(r'-?\d+',record['sourceSize']))
        assert (w,h)==(tw,th)
        elements.append(dict(Name=e['name'],X=px+offsets[page][0],Y=py+offsets[page][1],Width=w,Height=h,SourceWidth=sw,SourceHeight=sh,TrimX=sx,TrimY=sy,Rotated=bool(record['rotated'])))
        sizes[e['id']]=SimpleNamespace(width=sw,height=sh,size=(sw,sh))
    actions=[];clips=[];all_bounds=[]
    for action in animation['actions']:
        bounds=action_bounds(action,sizes,translation_scale);all_bounds.append(bounds)
        frames=[];cues=[]
        for n,frame in enumerate(action['frames']):
            last={p[0]:i for i,p in enumerate(frame['elements'])}
            poses=[dict(zip(['Element','Alpha','A','B','C','D','X','Y'],[p[0]-1,*p[1:]])) for i,p in enumerate(frame['elements']) if last[p[0]]==i]
            events=[dict(Type=e['type'],Argument=e['argument'],Position=e['position'],Matrix=e['matrix'],Flags=e['flags']) for e in frame['events']]
            frames.append(dict(Poses=poses,Events=events))
            for e in frame['events']:
                if str(e.get('argument','')).endswith('.mp3'): cues.append(dict(Time=n/action['fps'],Resource='Zatod/UI/Summon/Audio/'+Path(e['argument']).stem))
        actions.append(dict(Name=action['name'],Fps=action['fps'],MinX=bounds[0],MinY=bounds[1],MaxX=bounds[2],MaxY=bounds[3],Frames=frames))
        clips.append(dict(State=action['name'],FramesPerSecond=round(action['fps']),Loop=action['name']=='Loop',SourceDurationSeconds=len(frames)/action['fps'],SourceFrames=['native:'+str(i) for i in range(len(frames))],FrameTimes=[i/action['fps'] for i in range(len(frames))],AudioCues=cues))
    base=next((a for a in actions if a['Name']=='Loop'),actions[0])
    folder=project/'Assets/Zatod/Resources/Zatod'/resource;folder.mkdir(parents=True,exist_ok=True)
    atlas.save(folder/'PartsAtlas.png')
    (folder/'AtlasAnimation.txt').write_text(json.dumps(dict(Version=1,TextureResource='Zatod/'+resource+'/PartsAtlas',TranslationScale=translation_scale,PixelsPerUnit=100,CanvasScale=1,Elements=elements,Actions=actions),separators=(',',':')),encoding='utf-8')
    (folder/'AnimationSet.txt').write_text(json.dumps(dict(NativeAuthoring=True,HeroId=resource,AtlasResource='Zatod/'+resource+'/AtlasAnimation',CanvasWidth=base['MaxX']-base['MinX'],CanvasHeight=base['MaxY']-base['MinY'],PixelsPerUnit=100,AnchorPixelX=-base['MinX'],AnchorPixelY=-base['MinY'],Clips=clips),indent=2),encoding='utf-8')
    for image in pages+list(sprites.values())+[atlas]: image.close()
    return dict(Resource=resource,Source=str(source.relative_to(ROOT)),NativePages=len(pages),AtlasSize=[width,height],Actions=len(actions),Frames=sum(len(a['Frames']) for a in actions),OldPixels=0,NewPixels=width*height)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity-project',type=Path,default=ROOT/'Unity')
    parser.add_argument('--only',nargs='+')
    parser.add_argument('--new-resource',nargs='+',help='Author new native sets, without frame bakes')
    parser.add_argument('--report',type=Path,default=ROOT/'Artifacts/AtlasMigration/export.json')
    args=parser.parse_args();project=args.unity_project.resolve()
    paths=sorted((project/'Assets/Zatod/Resources/Zatod').rglob('AnimationSet.txt'))
    if args.only:
        wanted=set(args.only);paths=[p for p in paths if p.parent.name in wanted]
        if wanted-{p.parent.name for p in paths}:
            raise ValueError('Unknown resources: '+str(wanted-{p.parent.name for p in paths}))
    rows=[]
    if args.new_resource:
        paths=[]
        for resource in args.new_resource: rows.append(import_new_resource(project,resource))
    for p in paths:
        row=export(project,p);rows.append(row)
        if len(rows)%25==0:print('Exported',len(rows),'/',len(paths),p.parent.name,flush=True)
    args.report.parent.mkdir(parents=True,exist_ok=True)
    args.report.write_text(json.dumps(dict(Resources=len(rows),Actions=sum(r['Actions'] for r in rows),Frames=sum(r['Frames'] for r in rows),
                                         OldPixels=sum(r['OldPixels'] for r in rows),NewPixels=sum(r['NewPixels'] for r in rows),Rows=rows),indent=2)+'\n')
    print('DONE',len(rows),'resources',flush=True)


if __name__=='__main__':
    main()
