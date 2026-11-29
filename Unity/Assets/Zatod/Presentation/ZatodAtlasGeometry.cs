using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Zatod.Animation;

namespace Zatod.Presentation
{
    // Shared affine geometry for battlefield meshes and masked Canvas graphics.
    // The weak cache shares immutable timelines without retaining unloaded TextAssets.
    public sealed class ZatodAtlasGeometry
    {
        static readonly ConditionalWeakTable<TextAsset,ZatodAtlasAnimationData> cache=new ConditionalWeakTable<TextAsset,ZatodAtlasAnimationData>();
        public readonly ZatodAtlasAnimationData Data;
        public readonly Texture2D Texture;
        public readonly List<Vector3> Vertices=new List<Vector3>();
        public readonly List<Vector2> Uvs=new List<Vector2>();
        public readonly List<Color32> Colors=new List<Color32>();
        public readonly List<int> Triangles=new List<int>();
        public Bounds LocalBounds { get; private set; }
        public string CurrentAction { get; private set; }
        public int CurrentFrame { get; private set; }=-1;
        readonly Dictionary<string,ZatodAtlasAction> actions=new Dictionary<string,ZatodAtlasAction>(StringComparer.Ordinal);
        public static ZatodAtlasAnimationData Read(TextAsset text)
        {
            if(text==null)throw new ArgumentNullException(nameof(text));
            return cache.GetValue(text,asset=>JsonUtility.FromJson<ZatodAtlasAnimationData>(asset.text));
        }
        public ZatodAtlasGeometry(string resource)
        {
            var text=Resources.Load<TextAsset>(resource);
            if(text==null)throw new System.IO.FileNotFoundException("Missing atlas timeline: "+resource);
            Data=Read(text);
            if(Data.Version!=1 || Data.PixelsPerUnit<=0)throw new InvalidOperationException("Unsupported atlas timeline: "+resource);
            Texture=Resources.Load<Texture2D>(Data.TextureResource);
            if(Texture==null)throw new System.IO.FileNotFoundException(Data.TextureResource);
            foreach(var action in Data.Actions)actions.Add(action.Name,action);
        }
        public bool Sample(string state,int frame)
        {
            if(!actions.TryGetValue(state,out var action))throw new InvalidOperationException("Missing atlas action: "+state);
            frame=Mathf.Clamp(frame,0,action.Frames.Length-1);
            if(state==CurrentAction && frame==CurrentFrame)return false;
            CurrentAction=state;CurrentFrame=frame;Vertices.Clear();Uvs.Clear();Colors.Clear();Triangles.Clear();
            foreach(var pose in action.Frames[frame].Poses)
            {
                if(pose.Alpha==0 || Mathf.Abs(pose.A*pose.D-pose.B*pose.C)<1e-10f)continue;
                var part=Data.Elements[pose.Element];int start=Vertices.Count;
                AddCorner(part,pose,0,0);AddCorner(part,pose,1,0);AddCorner(part,pose,0,1);AddCorner(part,pose,1,1);
                Triangles.Add(start);Triangles.Add(start+1);Triangles.Add(start+2);
                Triangles.Add(start+2);Triangles.Add(start+1);Triangles.Add(start+3);
            }
            float ppu=Data.PixelsPerUnit;
            LocalBounds=new Bounds(new Vector3((action.MinX+action.MaxX)*.5f/ppu,-(action.MinY+action.MaxY)*.5f/ppu,0),
                new Vector3((action.MaxX-action.MinX)/ppu,(action.MaxY-action.MinY)/ppu,.01f));return true;
        }
        void AddCorner(ZatodAtlasElement part,ZatodAtlasPose pose,int right,int bottom)
        {
            float u=part.TrimX+right*part.Width-part.SourceWidth*.5f,v=part.TrimY+bottom*part.Height-part.SourceHeight*.5f;
            Vertices.Add(new Vector3((pose.A*u+pose.C*v+pose.X*Data.TranslationScale)/Data.PixelsPerUnit,
                -(pose.B*u+pose.D*v+pose.Y*Data.TranslationScale)/Data.PixelsPerUnit,0));
            // Native packed cells touch. Sample inside their edge texels so bilinear
            // filtering cannot pull a neighbouring part into a rotating silhouette.
            float x=part.Rotated?part.X+.5f+(1-bottom)*Mathf.Max(0,part.Height-1):part.X+.5f+right*Mathf.Max(0,part.Width-1);
            float y=part.Rotated?part.Y+.5f+right*Mathf.Max(0,part.Width-1):part.Y+.5f+bottom*Mathf.Max(0,part.Height-1);
            Uvs.Add(new Vector2(x/Texture.width,1-y/Texture.height));Colors.Add(new Color32(255,255,255,(byte)pose.Alpha));
        }
        public void Reset(){CurrentAction=null;CurrentFrame=-1;}
    }
}
