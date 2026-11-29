using UnityEngine;
using UnityEngine.UI;

namespace Zatod.Presentation
{
    // Canvas-native parts retain UI masking, alpha, sibling order and safe-area layout.
    public sealed class ZatodAtlasGraphic : MaskableGraphic
    {
        ZatodAtlasGeometry geometry;
        float pixelScale=1,horizontalScale=1;
        public override Texture mainTexture=>geometry?.Texture??Texture2D.whiteTexture;
        public Bounds PixelBounds=>new Bounds(geometry.LocalBounds.center*100,geometry.LocalBounds.size*100);
        public float CanvasScale=>geometry.Data.CanvasScale;
        public int CurrentFrame=>geometry.CurrentFrame;
        public int QuadCount=>geometry.Vertices.Count/4;
        public void Initialize(string resource){geometry=new ZatodAtlasGeometry(resource);raycastTarget=false;SetMaterialDirty();}
        public void Sample(string state,int frame,float scale)
        {
            bool changed=geometry.Sample(state,frame);
            if(changed || pixelScale!=scale || horizontalScale!=1){pixelScale=scale;horizontalScale=1;SetVerticesDirty();}
        }
        public void StretchWidth(float width){horizontalScale=width/Mathf.Max(.001f,PixelBounds.size.x*pixelScale);SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();if(geometry==null || geometry.CurrentFrame<0)return;
            for(int i=0;i<geometry.Vertices.Count;i++)
            {
                var point=geometry.Vertices[i]*100*pixelScale;point.x*=horizontalScale;
                helper.AddVert(point,(Color)geometry.Colors[i]*color,geometry.Uvs[i]);
            }
            for(int i=0;i<geometry.Triangles.Count;i+=3)helper.AddTriangle(geometry.Triangles[i],geometry.Triangles[i+1],geometry.Triangles[i+2]);
        }
    }
}
