using System;
using System.Linq;

namespace NaRoom
{
    public enum Form { Box, Ramp, Cylinder, Chamfer, Polygon }
    public enum Aperture { Rectangle, Oval, Arch, Polygon }

    public sealed partial class Layout
    {
        // A simple loop of normalized integer pairs, without a duplicate end.
        public static void CheckLoop(int[] xy)
        {
            if(xy==null || xy.Length<6 || xy.Length>128 || xy.Length%2!=0 || xy.Any(v=>v<0 || v>10000))
                throw new LayoutError("请画 3–64 个角。");
            int count=xy.Length/2;
            int X(int i)=>xy[(i%count)*2];
            int Y(int i)=>xy[(i%count)*2+1];
            int Turn(int a,int b,int c)=>(X(b)-X(a))*(Y(c)-Y(a))-(Y(b)-Y(a))*(X(c)-X(a));
            bool Separated(int a,int b,int c,int d)=>Math.Max(a,b)<Math.Min(c,d) || Math.Max(c,d)<Math.Min(a,b);
            for(int i=0;i<count;i++)
            {
                if(Turn(i,i+1,i+2)==0) throw new LayoutError("有重复点或连续三点共线，请移除多余的点。");
                for(int j=i+2;j<count;j++)
                {
                    if(i==0 && j==count-1 || Separated(X(i),X(i+1),X(j),X(j+1)) ||
                        Separated(Y(i),Y(i+1),Y(j),Y(j+1))) continue;
                    if((long)Turn(i,i+1,j)*Turn(i,i+1,j+1)<=0 && (long)Turn(j,j+1,i)*Turn(j,j+1,i+1)<=0)
                        throw new LayoutError("轮廓发生交叉，请按顺序绕一圈。");
                }
            }
        }
        public Layout ShapeBox(int id,Form form,int yaw,int bevel,int[] path=null)
        {
            var b=Solid(id);
            if(form==Form.Polygon) CheckLoop(path);
            if(!Enum.IsDefined(typeof(Form),form) || bevel<0 || form==Form.Chamfer &&
                (bevel<1 || bevel>=Math.Min(b.x1-b.x0,b.z1-b.z0)*.5f))
                throw new LayoutError("倒角宽度应小于短边的一半。");
            b.form=form;b.yaw=yaw%360;b.bevel=bevel;b.painted=false;
            b.path=form==Form.Polygon?(int[])path.Clone():null;
            if(b.Shaped && cuts.Any(c=>!c.wall && c.Affects(id)))
                throw new LayoutError("请先填回切洞，再改变白盒造型。");
            var p=Copy();
            p.solids.RemoveAll(s=>s.source==id);
            p.AddSolid(b);p.FollowRoofs();return p;
        }
    }
}
