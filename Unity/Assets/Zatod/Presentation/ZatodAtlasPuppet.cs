using UnityEngine;

namespace Zatod.Presentation
{
    // A whole native part animation uses one dynamic mesh and one atlas draw.
    public sealed class ZatodAtlasPuppet : MonoBehaviour
    {
        public MeshRenderer Renderer { get; private set; }
        public int CurrentFrame=>geometry.CurrentFrame;
        public int QuadCount=>geometry.Vertices.Count/4;
        public Bounds LocalBounds=>geometry.LocalBounds;
        public Color Tint { get; private set; }=Color.white;
        ZatodAtlasGeometry geometry;
        MaterialPropertyBlock properties;
        Mesh mesh;
        public void Initialize(string resource)
        {
            properties=new MaterialPropertyBlock();geometry=new ZatodAtlasGeometry(resource);
            mesh=new Mesh{name="Zatod native atlas puppet"};mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;Renderer=gameObject.AddComponent<MeshRenderer>();
            Renderer.sharedMaterial=Resources.Load<Material>("Zatod/Atlas/AtlasSprite");
            if(Renderer.sharedMaterial==null)throw new System.IO.FileNotFoundException("Zatod/Atlas/AtlasSprite");
            Renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;Renderer.receiveShadows=false;Renderer.enabled=false;
            ApplyAppearance(null,Color.white,0);
        }
        public void Sample(string state,int frame)
        {
            Renderer.enabled=true;if(!geometry.Sample(state,frame))return;
            mesh.Clear();mesh.SetVertices(geometry.Vertices);mesh.SetUVs(0,geometry.Uvs);mesh.SetColors(geometry.Colors);
            mesh.SetTriangles(geometry.Triangles,0,false);mesh.bounds=geometry.LocalBounds;
        }
        public void ApplyAppearance(MaterialPropertyBlock source,Color tint,int sortingOrder)
        {
            Tint=tint;
            Renderer.SetPropertyBlock(source);properties.Clear();Renderer.GetPropertyBlock(properties);
            properties.SetTexture("_MainTex",geometry.Texture);properties.SetColor("_Color",tint);
            Renderer.SetPropertyBlock(properties);Renderer.sortingOrder=sortingOrder;
        }
        public void ResetForReuse(){Renderer.enabled=false;geometry.Reset();ApplyAppearance(null,Color.white,0);}
        void OnDestroy(){if(mesh!=null){if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);}}
    }
}
