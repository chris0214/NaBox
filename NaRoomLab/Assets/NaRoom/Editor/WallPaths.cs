using System;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace NaRoom
{
    public sealed partial class NaRoomWindow
    {
        static Vector3 ToScene(PlanPoint p)=>new Vector3((float)p.x*.001f,0,(float)p.z*.001f);
        static Vector3 AlongWall(Wall w,float at)=>ToScene(w.Direction((at-w.a)/w.Length)*1000);
        static Vector3 WallNormal(Wall w,float at)
        {
            if(w.vertical)return Vector3.right;
            var d=AlongWall(w,at);
            return new Vector3(-d.z,0,d.x);
        }
        static Vector3[] Course(Wall w,int left,int right,float lateral=0,float height=0)
        {
            int count=Math.Max(1,Mathf.CeilToInt(w.Steps*Math.Abs(right-left)/(float)w.Length));
            var pts=new Vector3[count+1];
            for(int i=0;i<=count;i++)
                pts[i]=ToScene(w.OnWall(left+(right-left)*(i/(double)count),lateral*1000))+Vector3.up*height;
            return pts;
        }

        // A swept aperture is a set of narrow oriented volumes. A single
        // axis-aligned box would claim the empty space behind an arc.
        static bool HitCourse(Ray ray,Wall w,int left,int right,int bottom,int top,float offset,float width,out float hit)
        {
            hit=float.PositiveInfinity;
            var line=Course(w,left,right,offset,(top+bottom)*.0005f);
            for(int i=1;i<line.Length;i++)
            {
                Vector3 d=line[i]-line[i-1],c=(line[i]+line[i-1])*.5f;
                if(d.sqrMagnitude<1e-10f)continue;
                var local=Quaternion.Inverse(Quaternion.LookRotation(d));
                var r=new Ray(local*(ray.origin-c),local*ray.direction);
                var box=new Bounds(Vector3.zero,new Vector3(width,(top-bottom)*.001f,d.magnitude+.004f));
                if(box.IntersectRay(r,out float t) && t>=0)hit=Math.Min(t,hit);
            }
            return !float.IsInfinity(hit);
        }

        static void PortalPlan(Portal p,Fixture f,Color edge)
        {
            var w=p.path;
            float t=p.thickness*.0005f;
            var lower=Course(w,p.left,p.right,-t);var upper=Course(w,p.left,p.right,t);
            bool glass=f.kind==FixtureKind.Window;
            Handles.color=glass?new Color(.81f,.95f,.98f):PlanPaper;
            for(int i=1;i<lower.Length;i++)
                Handles.DrawAAConvexPolygon(lower[i-1],lower[i],upper[i],upper[i-1]);
            Handles.color=edge;
            if(glass || f.DoorClosed)
            {
                Handles.DrawAAPolyLine(1.8f,upper);Handles.DrawAAPolyLine(1.8f,lower);
                Handles.DrawAAPolyLine(glass?1.5f:3,Course(w,p.left,p.right));
                int n=glass?f.count:Math.Max(1,f.style);
                for(int i=0;i<=n;i++)
                {
                    int station=p.left+(p.right-p.left)*i/n;
                    Handles.DrawLine(ToScene(w.OnWall(station,-t*1000)),ToScene(w.OnWall(station,t*1000)),2);
                }
                return;
            }
            if(f.style==0)return;
            float span=(p.right-p.left)*.001f/f.style;int side=f.reverse?-1:1;
            foreach(int end in f.style==1?new[]{p.left}:new[]{p.left,p.right})
            {
                var h=At(w,end);int flip=end==p.left?1:-1;
                var d=WallNormal(w,end)*side;
                if(f.craft==Craft.Kyoto)
                {
                    int other=end-flip*(p.right-p.left)/f.style;
                    Handles.DrawAAPolyLine(3,Course(w,end,other,side*(t+.10f)));
                }
                else
                {
                    Handles.DrawLine(h,h+d*span,3);
                    Handles.DrawWireArc(h,Vector3.up,d,90*flip*side,span);
                }
            }
        }

        int GlassSpan(Layout p,Wall w,ref int at,int wanted,ref Fixture frame)
        {
            if(w.bow==0 || frame.kind!=FixtureKind.Window || frame.style!=3 || !wrapGlass)return wanted;
            int l=w.a,r=w.b;
            foreach(var cut in p.cuts.Where(c=>c.wall && c.host==w.id))
            {
                if(cut.right<=at)l=Math.Max(l,cut.right);
                if(cut.left>=at)r=Math.Min(r,cut.left);
            }
            foreach(var d in p.openings.Where(o=>o.wall==w.id))
            {
                if(w.a+d.Right<=at)l=Math.Max(l,w.a+d.Right);
                if(w.a+d.Left>=at)r=Math.Min(r,w.a+d.Left);
            }
            int width=Math.Min(6600,(r-l-480)/100*100);
            if(width<500) return wanted;
            at=Mathf.Clamp(at,l+240+width/2,r-240-width/2);
            if(r-l-width-480<100)at=(l+r)/2;
            frame.count=Mathf.Clamp(Mathf.CeilToInt(width/1250f),1,12);
            return width;
        }
    }
}
