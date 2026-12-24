using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NaRoom
{
    internal sealed partial class FixtureMesh
    {
        bool contourSurface;

        // Keep the same UV at shared roof vertices even when the triangle
        // winding is corrected by Tri. Leave soffits and flashing separate.
        void RoofSkin(Vector3 a,Vector3 b,Vector3 c,Vector2 ta,Vector2 tb,Vector2 tc,int material,
            Vector3 na=default,Vector3 nb=default,Vector3 nc=default)
        {
            int first=points.Count;
            Tri(a,b,c,(a+b+c)/3-Up*.1f,material);
            if(points.Count==first)return;
            bool reversed=points[first+1].Equals(c);
            uv[first]=ta;uv[first+1]=reversed?tc:tb;uv[first+2]=reversed?tb:tc;
            if(na==default)return;
            if(polished==null)polished=new List<(int,Vector3)>();
            polished.Add((first,na));polished.Add((first+1,reversed?nc:nb));polished.Add((first+2,reversed?nb:nc));
        }

        // Each pitched cover is the lower envelope of its planes. At a
        // junction only the higher of the two covers is visible. Do all
        // clipping in plan millimetres, before building any render meshes.
        readonly struct RoofPlane
        {
            internal readonly PlanPoint gradient;
            readonly double offset;
            internal RoofPlane(PlanPoint gradient,double offset)
            {this.gradient=gradient;this.offset=offset;}
            internal double At(PlanPoint p)=>p.Dot(gradient)+offset;
        }

        sealed class CoverPlanes
        {
            internal readonly Fixture roof;
            internal readonly List<RoofPlane> faces=new List<RoofPlane>();
            internal readonly double peak;
            internal readonly int skin;
            readonly double z0,depth;

            internal CoverPlanes(Fixture item,PlanPoint[] ring,bool connected)
            {
                roof=item;
                skin=!item.Dressed?Tile:item.craft==Craft.Jiangnan?PanGrey:
                    item.craft==Craft.Kyoto?PanSilver:item.craft==Craft.Deco?Copper:Welsh;
                var x=item.RidgeAlongZ?new PlanPoint(0,1):new PlanPoint(1,0);
                var z=item.RidgeAlongZ?new PlanPoint(1,0):new PlanPoint(0,1);
                z0=ring.Min(p=>p.z);
                depth=Math.Max(1,ring.Max(p=>p.z)-z0);
                double left=ring.Min(x.Dot),right=ring.Max(x.Dot),near=ring.Min(z.Dot),far=ring.Max(z.Dot);
                double half=(right-left)/2,run=(far-near)/2;
                if(half<1 || run<1)throw new LayoutError("屋顶轮廓太窄，请检查墙角。");
                peak=item.style==0?Math.Max(1,item.height-90):item.height;
                double span=item.style==1?run*2:run;
                void Ramp(PlanPoint along,double zero,double length)
                {
                    faces.Add(new RoofPlane(along*(peak/length),-zero*peak/length));
                }
                if(item.style==0)faces.Add(new RoofPlane(default,peak));
                else
                {
                    Ramp(z,near,span);
                    if(item.style>=2)Ramp(z*-1,-far,run);
                }
                if(item.style>=3)
                {
                    double end=item.style==4?half:Math.Min(half*.84,run);
                    Ramp(x,left,end);
                    Ramp(x*-1,-right,end);
                }
                else if(connected)
                {
                    // End the *extension* inside the neighbour. Without this
                    // limit a long gable could cross the court to the far wing.
                    double fall=Math.Min(run,Math.Max(200,peak*1.5));
                    Ramp(x,left-fall,fall);
                    Ramp(x*-1,-right-fall,fall);
                    if(item.style==0)Ramp(z,near-fall,fall);
                    if(item.style<2)Ramp(z*-1,-far-fall,fall);
                }
            }

            // A return wing should meet the back plane of the crossing roof
            // directly. An arbitrary end bevel leaves a small extra triangle.
            internal void JoinWing(CoverPlanes main,Wall wall)
            {
                if(roof.style!=2 || main.roof.style<2 || main.roof.style>3 ||
                    roof.RidgeAlongZ==main.roof.RidgeAlongZ || Math.Abs(peak-main.peak)>.01)return;
                var axis=roof.RidgeAlongZ?new PlanPoint(0,1):new PlanPoint(1,0);
                if(Math.Abs((wall.Q-wall.P).Unit.Dot(axis))>.1)return;
                var g=(wall.P+wall.Q)*.5;
                int end=faces[2].At(g)<faces[3].At(g)?0:1;
                var back=main.faces[end];
                if(back.At(g)<peak-.01)return;
                faces[2+end]=back;
                if(main.roof.style!=3)return;

                // At an L corner use the same outward plane on both arms.
                // In a T junction both end hips of the main roof remain.
                var cross=roof.RidgeAlongZ?new PlanPoint(1,0):new PlanPoint(0,1);
                double left=Math.Min(wall.P.Dot(cross),wall.Q.Dot(cross));
                double right=Math.Max(wall.P.Dot(cross),wall.Q.Dot(cross));
                double low=roof.RidgeAlongZ?main.roof.x:main.roof.z;
                double high=roof.RidgeAlongZ?main.roof.endX:main.roof.endZ;
                var middle=cross*((low+high)*.5);
                if(Math.Abs(left-low)<1 && faces[0].At(middle)>=peak && faces[0].At(cross*low)>=0)
                    main.faces[2]=faces[0];
                if(Math.Abs(right-high)<1 && faces[1].At(middle)>=peak && faces[1].At(cross*high)>=0)
                    main.faces[3]=faces[1];
            }

            internal double Height(PlanPoint p)
            {
                double y=double.PositiveInfinity;
                foreach(var face in faces)y=Math.Min(y,face.At(p));
                return y;
            }

            internal Vector2 UV(PlanPoint p,RoofPlane face)
            {
                bool slate=skin==Welsh,pan=skin==PanGrey || skin==PanSilver;
                if(face.gradient.Length<1e-10)
                    return slate?new Vector2((float)(p.x/4500),(float)(.009+.898*(p.z-z0)/depth)):
                        new Vector2((float)(p.x/1000),(float)(p.z/1000));
                double along=p.Dot(face.gradient.Unit.Left);
                double slope=peak*Math.Sqrt(1+1/face.gradient.Dot(face.gradient));
                double t=face.At(p)/peak;
                // Keep the metal border at the top of the slate sheet out
                // of the repeated courses. The pan map contains two tiles.
                return new Vector2((float)(along/(slate?4500:pan?460:1000)),
                    (float)(slate?.009+Math.Min(.898,slope/4500)*t:slope*t/(pan?660:1000)));
            }
        }

        // Clip against a half-plane, snapping small distances to zero
        // to avoid slivers along coincident planes and the ridge.
        static List<PlanPoint> ClipPitch(List<PlanPoint> poly,Func<PlanPoint,double> distance)
        {
            const double eps=1e-7;
            if(poly.Count<3)return poly;
            var result=new List<PlanPoint>(poly.Count+1);
            var a=poly[poly.Count-1];
            double u=distance(a);
            foreach(var b in poly)
            {
                double v=distance(b);
                if(u>eps && v< -eps || u< -eps && v>eps)result.Add(a+(b-a)*(u/(u-v)));
                if(v>=-eps)result.Add(b);
                a=b;u=v;
            }
            return result;
        }

        // Remove just the intersection where every plane of 'other' is
        // above the current face. Equal faces belong to the older cover.
        static IEnumerable<List<PlanPoint>> Exposed(List<PlanPoint> patch,RoofPlane own,
            int id,CoverPlanes other)
        {
            var inside=patch;
            List<List<PlanPoint>> outside=null;
            foreach(var plane in other.faces)
            {
                double Delta(PlanPoint p)=>plane.At(p)-own.At(p);
                double lo=double.PositiveInfinity,hi=double.NegativeInfinity;
                foreach(var p in inside)
                {
                    double d=Delta(p);
                    lo=Math.Min(lo,d);hi=Math.Max(hi,d);
                }
                if(hi<=1e-7 && (lo< -1e-7 || other.roof.id>id))
                {yield return patch;yield break;}
                if(lo>=-1e-7)continue;
                if(outside==null)outside=new List<List<PlanPoint>>();
                outside.Add(ClipPitch(inside,p=>-Delta(p)));
                inside=ClipPitch(inside,Delta);
                if(inside.Count<3){yield return patch;yield break;}
            }
            if(outside!=null)foreach(var part in outside)if(part.Count>=3)yield return part;
        }

        static IEnumerable<(CoverPlanes source,int side,List<PlanPoint> polygon)> RoofPatches(
            List<PlanPoint> patch,CoverPlanes[] covers)
        {
            foreach(var source in covers)
            for(int i=0;i<source.faces.Count;i++)
            {
                var face=source.faces[i];
                var poly=patch;
                for(int j=0;j<source.faces.Count && poly.Count>=3;j++)
                {
                    if(i==j)continue;
                    var plane=source.faces[j];
                    poly=ClipPitch(poly,p=>plane.At(p)-face.At(p));
                }
                if(poly.Count<3)continue;
                var pieces=new List<List<PlanPoint>>{poly};
                foreach(var other in covers)
                {
                    if(other==source || pieces.Count==0)continue;
                    var next=new List<List<PlanPoint>>();
                    foreach(var piece in pieces)next.AddRange(Exposed(piece,face,source.roof.id,other));
                    pieces=next;
                }
                foreach(var piece in pieces)yield return (source,i,piece);
            }
        }
        static bool RoundEave(PlanPoint[] ring)
        {
            if(ring.Length<12)return false;
            double perimeter=0,longest=0;
            for(int i=0;i<ring.Length;i++)
            {
                var a=ring[i]-ring[(i+ring.Length-1)%ring.Length];
                var b=ring[(i+1)%ring.Length]-ring[i];
                if(a.Unit.Dot(b.Unit)<.98 || a.Cross(b)<-.001)return false;
                perimeter+=b.Length;longest=Math.Max(longest,b.Length);
            }
            return longest<perimeter*.08;
        }

        // A texture cannot close at a triangle fan's single UV apex.
        // Unroll the courses in concentric rings, end on an integral repeat
        // and close the last few centimetres separately under the ridge.
        void RingRoof(PlanPoint[] ring,CoverPlanes cover,double bend,int edge,bool fine,bool physical)
        {
            int n=ring.Length;
            bool turn=f.RidgeAlongZ;
            double X(PlanPoint p)=>turn?p.z:p.x;
            double Z(PlanPoint p)=>turn?p.x:p.z;
            PlanPoint Plan(double x,double z)=>turn?new PlanPoint(z,x):new PlanPoint(x,z);
            double mx=(ring.Max(X)+ring.Min(X))*.5,mz=(ring.Max(Z)+ring.Min(Z))*.5;
            double half=ring.Max(X)-mx,run=ring.Max(Z)-mz;
            double ridge=f.style==3?Math.Max(.16*half,half-run):0;
            double rise=cover.peak;
            double slope=Math.Sqrt(run*run+rise*rise);
            var arc=new double[n+1];
            for(int i=0;i<n;i++)arc[i+1]=arc[i]+(ring[(i+1)%n]-ring[i]).Length;
            bool slate=cover.skin==Welsh;
            int turns=Math.Max(1,(int)Math.Round(arc[n]/(slate?4500:Eastern?460:1000)));
            double rows=slate?Math.Min(.898,slope/4500):slope/(Eastern?660:1000);
            Vector2 Tex(int k,double t)=>new Vector2((float)(turns*arc[k]/arc[n]),(float)(.009+rows*t));
            PlanPoint Peak(int i)=>Plan(mx+ridge*(X(ring[i%n])-mx)/half,mz);
            Vector3 Point(int i,double t)
            {
                var p=ring[i%n]*(1-t)+Peak(i)*t;
                return new Vector3((float)p.x,(float)(f.elevation+90+rise*t*(1-bend+bend*t)),(float)p.z)*.001f;
            }
            Vector3 Normal(int i,double t)
            {
                var tangent=Point(i+1,t)-Point(i+n-1,t);
                var d=Peak(i)-ring[i%n];
                var climb=new Vector3((float)d.x,(float)(rise*(1-bend+2*bend*t)),(float)d.z);
                var normal=Vector3.Cross(tangent,climb).normalized;
                return normal.y<0?-normal:normal;
            }
            double limit=1-Math.Min(.05,38/Math.Max(half,run));
            int bands=physical||wire!=null?(bend>0?4:1):fine?8:5;
            for(int row=0;row<bands;row++)
            {
                double T(int j)=>limit*(1-Math.Pow(1-j/(double)bands,2));
                double a=T(row),b=T(row+1);
                for(int i=0;i<n;i++)
                {
                    var p=Point(i,a);var q=Point(i+1,a);
                    var r=Point(i+1,b);var s=Point(i,b);
                    var np=Normal(i,a);var nq=Normal(i+1,a);
                    var nr=Normal(i+1,b);var ns=Normal(i,b);
                    RoofSkin(p,q,r,Tex(i,a),Tex(i+1,a),Tex(i+1,b),cover.skin,np,nq,nr);
                    RoofSkin(p,r,s,Tex(i,a),Tex(i+1,b),Tex(i,b),cover.skin,np,nr,ns);
                }
            }
            for(int i=0;i<n;i++)
            {
                var p=Point(i,limit);var q=Point(i+1,limit);
                var r=Point(i+1,1);var s=Point(i,1);
                Quad(p,q,r,s,(p+q+r+s)*.25f-Up,Eastern?RoofMat:edge);
            }
            if(ridge>0 && fine && f.detail)
            {
                Vector3 Tip(double x)
                {
                    var p=Plan(x,mz);
                    return new Vector3((float)p.x,(float)(f.elevation+90+rise),(float)p.z)*.001f;
                }
                Bar(Tip(mx-ridge),Tip(mx+ridge),.108f,.074f,edge);
            }
        }
        void ContourRoof(Layout layout,bool physical)
        {
            var group=layout.RoofGroup(f);
            var loops=layout.RoofContours(f,Eaves(f),group,out var joins);
            if(loops.Count==0)return;
            bool fine=Rich && !physical;
            contourSurface=!physical && wire==null;
            int edge=f.Dressed?EaveWood:Dark;
            int band=f.Dressed && Eastern?EaveWood:Trim;
            const double lip=90;
            bool turn=f.RidgeAlongZ;
            double X(PlanPoint p)=>turn?p.z:p.x;
            double Z(PlanPoint p)=>turn?p.x:p.z;
            PlanPoint Plan(double x,double z)=>turn?new PlanPoint(z,x):new PlanPoint(x,z);
            Vector3 Pt(PlanPoint p,double h)=>new Vector3((float)p.x,f.elevation+(float)h,(float)p.z)*.001f;
            var all=loops.SelectMany(r=>r).ToArray();
            var covers=group.Select(r=>new CoverPlanes(r,r.id==f.id?all:
                layout.RoofContours(r,Eaves(r),group,out _).SelectMany(a=>a).ToArray(),group.Count>1)).ToArray();
            if(group.Count>1)
            {
                var byRoom=covers.ToDictionary(c=>c.roof.roofScope);
                foreach(var wall in layout.walls)
                {
                    if(!wall.Shared || !byRoom.TryGetValue(wall.minus,out var a) ||
                        !byRoom.TryGetValue(wall.plus,out var b))continue;
                    a.JoinWing(b,wall);b.JoinWing(a,wall);
                }
            }
            // A rounded corner on a hip roof must not erase the hip. Only
            // a closed, all-around curve should use a radial parameterization.
            bool round=f.style>=3 && group.Count==1 && loops.Count==1 && RoundEave(all);
            double peak=covers.Max(c=>c.peak);
            bool bent=group.All(t=>t.style>=2 && (t.craft==Craft.Jiangnan || t.craft==Craft.Kyoto));
            double bend=bent?(group.All(t=>t.craft==Craft.Jiangnan)?.52:.35):0;
            int rows=bent?5:1;
            double Lift(double h)
            {
                if(!bent)return lip+h;
                // Rooms can introduce different intermediate vertices on
                // the very same valley. Sample the same chord between two
                // height bands, not the parabola at those extra vertices.
                double s=h*rows/peak;
                double k=Math.Max(0,Math.Min(rows-1,Math.Floor(s)));
                double chord=(k*k+(s-k)*(2*k+1))/(rows*rows);
                return lip+h*(1-bend)+peak*bend*chord;
            }
            double Top(PlanPoint p)=>Lift(round?0:Math.Max(0,covers.Max(c=>c.Height(p))));

            void Panel(CoverPlanes source,int side,List<PlanPoint> poly)
            {
                var face=source.faces[side];
                double lo=poly.Min(face.At),hi=poly.Max(face.At);
                if(hi<-.001)return;
                Vector3 Point(PlanPoint p)=>Pt(p,Lift(face.At(p)));
                Vector3 Normal(PlanPoint p)
                {
                    var d=face.gradient*(1-bend+2*bend*face.At(p)/peak);
                    return new Vector3(-(float)d.x,1,-(float)d.z).normalized;
                }
                void Sheet(List<PlanPoint> piece)
                {
                    if(piece.Count<3)return;
                    var a=piece[0];
                    for(int i=2;i<piece.Count;i++)
                    {
                        var b=piece[i-1];var c=piece[i];
                        if(Math.Abs((b-a).Cross(c-a))<.1)continue;
                        RoofSkin(Point(a),Point(b),Point(c),source.UV(a,face),source.UV(b,face),source.UV(c,face),
                            source.skin,Normal(a),Normal(b),Normal(c));
                    }
                }
                // Common height bands keep the curved tile rows on both
                // sides of a valley coincident, including the collider.
                for(int k=1;k<rows;k++)
                {
                    double y=peak*k/rows;
                    if(y<=lo+.00001 || y>=hi-.00001)continue;
                    Sheet(ClipPitch(poly,p=>y-face.At(p)));
                    poly=ClipPitch(poly,p=>face.At(p)-y);
                }
                Sheet(poly);
                if(!fine || !source.roof.detail || side!=0 || source.roof.style<2 || source.roof.style>3)return;
                for(int i=0;i<poly.Count;i++)
                {
                    var a=poly[i];var b=poly[(i+1)%poly.Count];
                    if(Math.Abs(face.At(a)-source.peak)>.001 || Math.Abs(face.At(b)-source.peak)>.001 ||
                        (a-b).Length<1)continue;
                    Bar(Point(a),Point(b),.108f,.074f,edge);
                }
            }
            void Surface(List<PlanPoint> patch)
            {
                for(int i=2;i<patch.Count;i++)
                    Tri(Pt(patch[0],0),Pt(patch[i-1],0),Pt(patch[i],0),Pt(patch[0],0)+Up*.1f,edge);
                if(round)return;
                foreach(var piece in RoofPatches(patch,covers))Panel(piece.source,piece.side,piece.polygon);
            }
            // Sorted section pairs also cover recesses, separate wings and holes.
            var sections=all.Select(X).Distinct().OrderBy(q=>q).ToArray();
            for(int i=1;i<sections.Length;i++)
            {
                double l=sections[i-1],r=sections[i],middle=(l+r)/2;
                if(r-l<.0001)continue;
                var spans=new List<(double a,double b)>();
                foreach(var ring in loops)
                for(int j=0;j<ring.Length;j++)
                {
                    var p=ring[j];var q=ring[(j+1)%ring.Length];
                    if((X(p)<middle)==(X(q)<middle))continue;
                    double At(double x)=>Z(p)+(Z(q)-Z(p))*(x-X(p))/(X(q)-X(p));
                    spans.Add((At(l),At(r)));
                }
                spans.Sort((a,b)=>(a.a+a.b).CompareTo(b.a+b.b));
                for(int j=1;j<spans.Count;j+=2)
                {
                    var a=spans[j-1];var b=spans[j];
                    Surface(new List<PlanPoint>{Plan(l,a.a),Plan(r,a.b),Plan(r,b.b),Plan(l,b.a)});
                }
            }
            if(round)RingRoof(all,covers[0],bend,edge,fine,physical);

            // Split a fascia only where the visible slope or a curved
            // height band changes. No fascia through the adjoining roof.
            var planes=covers.SelectMany(c=>c.faces).ToArray();
            IEnumerable<double> Breaks(PlanPoint a,PlanPoint b)
            {
                yield return 0;
                if(!round)
                {
                    var cuts=new SortedSet<double>{0,1};
                    void Cross(double u,double v)
                    {
                        if(u*v<0)cuts.Add(u/(u-v));
                    }
                    for(int i=0;i<planes.Length;i++)
                    {
                        double l=planes[i].At(a),r=planes[i].At(b);
                        for(int j=0;j<i;j++)Cross(l-planes[j].At(a),r-planes[j].At(b));
                        for(int j=1;j<rows;j++)Cross(l-peak*j/rows,r-peak*j/rows);
                    }
                    var list=cuts.ToList();
                    for(int k=1;k<list.Count-1;k++)
                    {
                        double t=list[k];
                        if(t-list[k-1]<1e-9 || 1-t<1e-9)continue;
                        var m=a+(b-a)*t;
                        double h=covers.Max(c=>c.Height(m));
                        if(planes.Count(g=>Math.Abs(g.At(m)-h)<.001)>1 ||
                            rows>1 && Math.Abs(h*rows/peak-Math.Round(h*rows/peak))<1e-6)yield return t;
                    }
                }
                yield return 1;
            }
            for(int n=0;n<loops.Count;n++)
            for(int i=0;i<loops[n].Length;i++)
            {
                if(joins[n][i])continue;
                var ring=loops[n];
                var p=ring[i];var q=ring[(i+1)%ring.Length];
                var d=(q-p).Unit;
                var inward=new Vector3((float)-d.z,0,(float)d.x);
                var breaks=Breaks(p,q).ToArray();
                for(int j=1;j<breaks.Length;j++)
                {
                    var a=p+(q-p)*breaks[j-1];var b=p+(q-p)*breaks[j];
                    var highA=Top(a);var highB=Top(b);
                    var u=Pt(a,highA);var v=Pt(b,highB);
                    var inner=(Pt(a,0)+Pt(b,0))*.5f+inward*.06f;
                    var lowerA=Pt(a,highA-lip);var lowerB=Pt(b,highB-lip);
                    if(highA>lip+.01 || highB>lip+.01)
                        Quad(Pt(a,0),Pt(b,0),lowerB,lowerA,inner,band);
                    // A continuous folded lip. Separate boxes on every
                    // sample had overlapping caps and hidden inner faces.
                    if(fine && f.detail && f.style!=0)
                    {
                        var a1=u-Up*.033f;var b1=v-Up*.033f;
                        Quad(lowerA,lowerB,b1,a1,inner,edge);
                        Quad(a1,b1,v,u,inner,f.Dressed && Deco?Gold:Dark);
                    }
                    else Quad(lowerA,lowerB,v,u,inner,edge);
                }
                if(f.style!=0 || !f.detail)continue;
                // A continuous, mitred parapet. Adjacent segments share every edge.
                PlanPoint Inset(int k,double depth)
                {
                    var at=ring[k];
                    var n1=(at-ring[(k+ring.Length-1)%ring.Length]).Unit.Left;
                    var n2=(ring[(k+1)%ring.Length]-at).Unit.Left;
                    return at+(n1+n2)*(depth/Math.Max(.28,1+n1.Dot(n2)));
                }
                int next=(i+1)%ring.Length;
                void Rim(double outer,double inner,double y,double height,int mat)
                {
                    var a=Pt(Inset(i,outer),y);var b=Pt(Inset(next,outer),y);
                    var c=Pt(Inset(next,inner),y);var h=Pt(Inset(i,inner),y);
                    var offset=Up*(float)height*.001f;var center=(a+b+c+h)*.25f+offset*.5f;
                    Quad(a,b,b+offset,a+offset,center,mat);
                    Quad(h,c,c+offset,h+offset,center,mat);
                    Quad(a+offset,b+offset,c+offset,h+offset,center,mat);
                    if(outer<0)Quad(a,b,c,h,center,mat);
                }
                Rim(4,115,f.height,143,band);
                if(!physical)Rim(-18,139,f.height+143,33,edge);
            }
        }
    }
}
