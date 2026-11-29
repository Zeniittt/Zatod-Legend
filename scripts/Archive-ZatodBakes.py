"""Move verified-unused bake inputs outside Unity while preserving every file.

Requires an Editor dependency proof for this exact project. The native atlases
must already be imported and the body prefabs migrated. No files are deleted.
"""
from pathlib import Path
import argparse
import json
import os


def inventory(path):
    return {p.relative_to(path).as_posix(): (p.stat().st_ino,p.stat().st_size,p.stat().st_mtime_ns)
            for p in path.rglob('*') if p.is_file()}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity-project',type=Path,required=True)
    parser.add_argument('--archive-root',type=Path,required=True)
    parser.add_argument('--proof',type=Path,required=True)
    parser.add_argument('--report',type=Path,required=True)
    args=parser.parse_args();project=args.unity_project.resolve();archive=args.archive_root.resolve()
    proof=json.loads(args.proof.read_text())
    if Path(proof['ProjectRoot']).resolve()!=project or proof.get('NoLegacyDependencies') is not True or proof.get('LegacyDependencies'):
        raise ValueError('A clean dependency proof for this exact project is required.')
    if archive.is_relative_to(project/'Assets'):
        raise ValueError('The archive must be outside Unity Assets.')
    rows=[]
    for name in ['Imported','LegacyBaked']:
        source=project/'Assets/Zatod/Art'/name;target=archive/name
        if not source.is_dir():
            raise FileNotFoundError(source)
        if target.exists() or (archive/(name+'.meta')).exists():
            raise FileExistsError(target)
        rows.append((name,source,target,inventory(source)))
    archive.mkdir(parents=True,exist_ok=True)
    report=[]
    for name,source,target,before in rows:
        os.rename(source,target)
        meta=source.with_name(source.name+'.meta')
        if meta.exists():os.rename(meta,archive/(name+'.meta'))
        if inventory(target)!=before:
            raise RuntimeError('Post-move inode/size/mtime mismatch: '+name)
        report.append(dict(Name=name,Files=len(before),LogicalBytes=sum(v[1] for v in before.values()),
                           Destination=str(target),InodeSizeMtimePreserved=True))
    args.report.parent.mkdir(parents=True,exist_ok=True)
    args.report.write_text(json.dumps(dict(Project=str(project),Archive=str(archive),Rows=report),indent=2)+'\n')
    print(json.dumps(report,indent=2))


if __name__=='__main__':
    main()
