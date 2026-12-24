using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        internal static string ModuleRoot;
        bool Rich=>!f.plain && wire==null;
        readonly Dictionary<string,(Vector3[] vertices,int[] triangles)> modules=
            new Dictionary<string,(Vector3[],int[])>();

        // The Sculta sources are in metres, Z up. Unity mirrors X on OBJ import.
        // Local axes here include size, so the fasteners aren't stretched with the span.
        void Stamp(string name,Vector3 origin,Vector3 x,Vector3 y,Vector3 z,int mat)
        {
            if(!modules.TryGetValue(name,out var part))
            {
                var obj=AssetDatabase.LoadAssetAtPath<GameObject>(ModuleRoot+name+".obj");
                var mf=obj?obj.GetComponentInChildren<MeshFilter>():null;
                if(!mf || !mf.sharedMesh) throw new LayoutError("缺少模型 "+name+"，请检查 Editor/Modules 目录。");
                var mesh=mf.sharedMesh;
                part=(mesh.vertices,mesh.triangles);modules.Add(name,part);
            }
            var vertices=new Vector3[part.vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                var v=part.vertices[i];
                vertices[i]=origin-x*v.x+y*v.y+z*v.z;
            }
            var index=part.triangles;
            bool mirror=Vector3.Dot(Vector3.Cross(-x,y),z)<0;
            for(int i=0;i<index.Length;i+=3)
            {
                var a=vertices[index[i]];var b=vertices[index[i+1]];var c=vertices[index[i+2]];
                var n=Vector3.Cross(b-a,c-a).normalized;
                Tri(a,b,c,a+(mirror?n:-n),mat);
            }
        }

        void KneeBraces(Layout plan,float w,float h)
        {
            var dir=(finish-start).normalized;
            var side=Vector3.Cross(Up,dir);
            float run=Vector3.Distance(start,finish);
            if(f.style==1)
            {
                foreach(float at in new[]{.12f,run-.12f})
                {
                    if(run<.5f) continue;
                    var pt=start+dir*at+Up*h*.5f;
                    Box(pt,side*(w+.026f),Up*h*.75f,dir*.13f,Dark);
                    foreach(int row in new[]{-1,1})
                    {
                        var bolt=pt+row*Up*h*.2f;
                        Tube(bolt-side*(w*.5f+.025f),bolt+side*(w*.5f+.025f),Mathf.Min(.018f,h*.12f),Brass,6);
                    }
                }
                return;
            }
            foreach(var post in plan.fixtures)
            {
                if(post.kind!=FixtureKind.Column || post.elevation+post.height<f.elevation-10 ||
                    post.elevation>=f.elevation || post.elevation+post.height>f.elevation+f.height+10) continue;
                var v=new Vector3(post.x-f.x,0,post.z-f.z)*.001f;
                float along=Vector3.Dot(v,dir),r=post.width*.0005f;
                if(along<0 || along>run || Mathf.Abs(Vector3.Dot(v,side))>r) continue;
                foreach(int sign in new[]{-1,1})
                {
                    float space=(sign<0?along:run-along)-r;
                    float size=Mathf.Min(1.12f,space/.48f,(f.elevation-post.elevation)*.001f/.41f,w/.1f);
                    if(size<.45f) continue;
                    Stamp("Corbel",start+dir*(along+sign*(r-.005f)),dir*(sign*size),side*size,Up*size,Wood);
                }
            }
        }

        // Parallel folds end at the hip, not above the neighbouring slope.
        // The last panel at each side absorbs the residual width.
        void Seams(Vector3 a,Vector3 b,Vector3 left,Vector3 right)
        {
            if(!Rich) return;
            float span=(b-a).magnitude;
            int n=Mathf.Clamp(Mathf.RoundToInt(span/.52f),2,128);
            float inset=Mathf.Clamp01(1-(right-left).magnitude/span)*.5f;
            for(int i=1;i<n;i++)
            {
                float u=(float)i/n;
                var from=Vector3.Lerp(a,b,u);
                var to=u<inset?Vector3.Lerp(a,left,u/inset):
                    u>1-inset?Vector3.Lerp(b,right,(1-u)/inset):
                    Vector3.Lerp(left,right,Mathf.InverseLerp(inset,1-inset,u));
                if((to-from).magnitude<.08f) continue;
                Bar(from+Up*.009f,to+Up*.009f,.022f,.034f,Dark);
            }
        }
        void Fascia(Vector3 a,Vector3 b)
        {
            if(!Rich) return;
            Bar(a-Up*.045f,b-Up*.045f,.068f,.095f,Wood);
            Bar(a+Up*.006f,b+Up*.006f,.099f,.028f,Dark);
            Bar(a-Up*.081f,b-Up*.081f,.074f,.009f,Brass);
        }

        void Baluster(Vector3 from,Vector3 to)
        {
            if(!Rich) {Tube(from,to,.019f,Dark,8);return;}
            Stamp("TurnedPost",from,Vector3.right,Vector3.forward,(to-from)/.92f,Wood);
            Tube(from+Up*.423f,from+Up*.448f,.036f,Brass,8);
        }
    }
}
