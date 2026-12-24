using System.Collections.Generic;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        // Keep the original slots for every other component, physics, and draft meshes.
        const int MillOak=41, MillWalnut=42, MillRose=43, MillRed=44, MillEnamel=45,
            MillJade=46, MillGraphite=47, MillBrass=48, MillGlass=49;
        bool joinery;
        Vector3 grain=Vector3.up,basis;
        Vector2 phase;
        List<(int index,Vector3 normal)> polished;
        int SurfaceSlot(int mat)
        {
            switch(mat)
            {
                case Cedar: case Wood:return MillOak;
                case Nut:return MillWalnut;
                case Red:return MillRed;
                case Plum:return MillRose;
                case Jade:return MillJade;
                case Stone:return f.kind==FixtureKind.Skirt?MillEnamel:mat;
                case Trim:return MillEnamel;
                case Glass:return MillGlass;
                case Black:return f.kind==FixtureKind.Window?Black:MillGraphite;
                case Dark:return MillGraphite;
                case Gold:case Brass:return MillBrass;
                default:return mat;
            }
        }

        // Face construction deliberately splits corners. Share only vertices
        // with identical shading, after tangent calculation. This also preserves
        // hard bevels, mirrored UVs and the authored normals of imported pieces.
        void CompactJoinery(Mesh mesh)
        {
            var positions=mesh.vertices;
            var tex=mesh.uv;
            var normals=mesh.normals;
            var tangents=mesh.tangents;
            var map=new Dictionary<(Vector3,Vector2,Vector3,Vector4),int>(positions.Length);
            var remap=new int[positions.Length];
            for(int i=0;i<positions.Length;i++)
            {
                var key=(positions[i],tex[i],normals[i],tangents[i]);
                if(!map.TryGetValue(key,out int compact))
                {
                    compact=map.Count;
                    map.Add(key,compact);
                    positions[compact]=positions[i];tex[compact]=tex[i];
                    normals[compact]=normals[i];tangents[compact]=tangents[i];
                }
                remap[i]=compact;
            }
            if(map.Count==positions.Length)return;
            mesh.Clear(false);
            mesh.SetVertices(positions,0,map.Count);
            mesh.SetUVs(0,tex,0,map.Count);
            mesh.SetNormals(normals,0,map.Count);
            mesh.SetTangents(tangents,0,map.Count);
            mesh.subMeshCount=faces.Count;
            int slot=0;
            foreach(var source in faces.Values)
            {
                var triangles=source.ToArray();
                for(int i=0;i<triangles.Length;i++)triangles[i]=remap[triangles[i]];
                mesh.SetTriangles(triangles,slot++,false);
            }
            mesh.RecalculateBounds();
        }

        void Grain(Vector3 along,Vector3 origin,int cut=0)
        {
            grain=along.normalized;
            basis=origin;
            // Deterministic offcuts. No scene random state or per-board textures.
            float n=(f.id%97)*.618034f+(cut%71)*.382f;
            phase=new Vector2(Mathf.Repeat(n,1),Mathf.Repeat(n*.731f,1));
        }

        // A continuous rectangular moulding. Skip the four invisible end
        // caps at the four mitres. The panel origin remains stable on resize.
        void Mitre(Panel p,float u,float v,float w,float h,float b,float d,int mat,float t=0)
        {
            for(int k=0;k<4;k++)
            {
                Vector3 P(int i,float r,float z)
                {
                    i%=4;
                    return p.At(u+(i<2?-1:1)*(w*.5f-r),v+(i==0||i==3?-1:1)*(h*.5f-r),t+z);
                }
                Grain(k%2==0?Up:p.x,p.At(u,v),k);
                var a=P(k,0,-d/2);var c=P(k+1,0,-d/2);
                var e=P(k,b,-d/2);var g=P(k+1,b,-d/2);
                var z=p.z*d;var mid=(a+c+e+g)*.25f+z*.5f;
                Quad(a,c,c+z,a+z,mid,mat);
                Quad(e,g,g+z,e+z,mid,mat);
                Quad(a,e,g,c,mid,mat);
                Quad(a+z,e+z,g+z,c+z,mid,mat);
            }
        }
        void Glazing(Panel p,float w,float h,float sill)
        {
            // The four edges are buried inside the gasket. Keep only the
            // two outward-facing sheets, leaving the collision slab unchanged.
            var centre=p.At(0,sill+h/2);
            Grain(Up,centre);
            foreach(int s in Signs)
            {
                float t=s*.006f;
                Quad(p.At(-w/2,sill,t),p.At(w/2,sill,t),p.At(w/2,sill+h,t),p.At(-w/2,sill+h,t),centre,Glass);
            }
        }

        void Bead(Panel p,float w,float h,float sill)
        {
            for(int j=0;j<4;j++)
            {
                Grain(j%2==0?Up:p.x,p.origin,j);
                Vector3 V(int i,float r,float t)
                {
                    i%=4;
                    return p.At((i<2?-1:1)*(w/2-r),sill+(i==0||i==3?r:h-r),t);
                }
                void Step(float a,float b,float c,float d,int mat)
                {
                    Quad(V(j,a,b),V(j+1,a,b),V(j+1,c,d),V(j,c,d),
                        V(j,0,0),mat);
                }
                foreach(int sign in Signs)
                {
                    Step(0,sign*.039f,.012f,sign*.032f,Dark);
                    Step(.012f,sign*.032f,.017f,sign*.012f,Black);
                }
                Step(.017f,-.012f,.017f,.012f,Black);
            }
        }

        // A real frame-and-panel leaf. Each rail and stile has a local cut of
        // the veneer. Cope, bead and panel slope meet on shared profile edges.
        void OakLeaf(Panel p,float w,float h)
        {
            float side=Mathf.Min(.109f,w*.20f);
            float baseRail=Mathf.Min(.181f,h*.143f);
            float head=Mathf.Min(.102f,h*.1f);
            float y=Mathf.Min(1.002f,h*.472f),half=Mathf.Min(.088f,h*.106f);
            float span=w-2*side;
            foreach(int s in Signs)
                p.Block(s*(w-side)/2,h/2,side,h,.045f,Cedar);
            void Rail(float lo,float hi)
            {
                if(hi<=lo)return;
                // Both ends butt into the stiles. Only the top and bottom rails
                // have an exposed narrow edge.
                var hub=p.At(0,(lo+hi)*.5f);
                Grain(p.x,hub,lo==0?1:hi==h?2:3);
                float r=span*.5f;
                foreach(int side in Signs)
                {
                    float z=.022f*side;
                    Quad(p.At(-r,lo,z),p.At(r,lo,z),p.At(r,hi,z),p.At(-r,hi,z),hub,Cedar);
                }
                if(lo==0 || hi==h)
                {
                    float v=lo==0?0:h;
                    Quad(p.At(-r,v,-.022f),p.At(r,v,-.022f),p.At(r,v,.022f),p.At(-r,v,.022f),hub,Cedar);
                }
            }
            Rail(0,baseRail);Rail(y-half,y+half);Rail(h-head,h);
            void Field(float lo,float hi)
            {
                float relief=Mathf.Min(1,Mathf.Min(span,hi-lo)/.29f);
                foreach(int s in Signs)
                {
                    float old=0,level=.0218f;
                    Vector3 Point(int i,float r,float t)
                    {
                        i%=4;
                        return p.At((i<2?-1:1)*(span*.5f-r),i==0||i==3?lo+r:hi-r,t*s);
                    }
                    void Band(float inset,float z,int material)
                    {
                        inset*=relief;
                        for(int j=0;j<4;j++)
                        {
                            Grain(j%2==0?Up:p.x,p.At(0,lo),j);
                            Quad(Point(j,old,level),Point(j+1,old,level),Point(j+1,inset,z),Point(j,inset,z),
                                p.At(0,(lo+hi)*.5f,-s*5),material);
                        }
                        old=inset;level=z;
                    }
                    Band(.004f,.025f,Cedar);Band(.010f,.025f,Cedar);
                    Band(.018f,.014f,Cedar);Band(.025f,.0135f,Nut);
                    Band(.053f,.0205f,Cedar);
                    Grain(Up,p.At(0,lo),4);
                    Quad(Point(0,old,level),Point(1,old,level),Point(2,old,level),Point(3,old,level),
                        p.At(0,lo),Cedar);
                }
            }
            Field(baseRail,y-half);Field(y+half,h-head);
            LeverSet(p,w,h,.0225f,y,false);
        }
    }
}
