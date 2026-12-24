using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace NaRoom
{
    public static class ProfileCheck
    {
        static void Check(bool value,string label)
        {
            if(!value) throw new InvalidOperationException("profile "+label);
        }
        public static void Run()
        {
            CraftMaterials.RequireLab();
            var p=new Layout();
            var path=new[]{0,0,10000,0,10000,5200,4600,5200,4600,10000,0,10000};
            foreach(var shape in new[]{Form.Ramp,Form.Cylinder,Form.Chamfer,Form.Polygon,Form.Box})
            {
                int x=p.solids.Count*2400;
                int key=p.nextId;
                p=p.Box(x,0,x+1700,1700,1700).ShapeBox(key,shape,shape==Form.Box?32:0,260,path);
            }
            p=p.Box(0,3000,11700,3300,3300);
            int wall=p.solids.Last().source;
            foreach(var shape in new[]{Aperture.Arch,Aperture.Oval,Aperture.Polygon})
            {
                int x=750+p.cuts.Count*3700;
                p=p.SetCut(new Cutout{host=wall,axis=2,left=x,right=x+2400,bottom=300,top=2700,shape=shape,path=path});
            }
            var d=EavesDemo.Create(p);
            Physics.SyncTransforms();
            float Height(float x,float z)=>Physics.Raycast(new Vector3(x,3,z),Vector3.down,out var hit,4)?hit.point.y:-1;
            bool Front(float x,float y)=>Physics.Raycast(new Vector3(x,y,2),Vector3.forward,2);
            Check(Mathf.Abs(Height(.5f,.65f)-.5f)<.005f,"slope height");
            Check(Height(2.48f,.08f)<0 && Height(3.25f,.8f)>1.68f,"round column");
            Check(Height(4.83f,.04f)<0 && Height(5.65f,.8f)>1.68f,"bevel");
            Check(Height(8.62f,1.4f)<0 && Height(7.4f,1.4f)>1.68f,"concave profile");
            Check(Height(9.65f,.04f)<0 && Height(10.45f,.8f)>1.68f,"rotate");
            Check(Front(.85f,2.56f) && !Front(.85f,.45f) && !Front(1.95f,2.50f),"arch");
            Check(Front(4.6f,.46f) && !Front(5.65f,1.55f),"circle");
            Check(!Front(8.5f,2.3f) && Front(10.2f,2.3f) && !Front(10.2f,.5f),"custom hole");
            var original=d.output;
            SceneBuilder.Apply(d,p.Slide(p.solids.First().source,150,0),"移动斜坡",true);
            Undo.FlushUndoRecordObjects();Undo.PerformUndo();
            Check(d.output==original && d.builtMeshes.Count==8,"profile undo");
            SceneBuilder.Apply(d,d.plan,"重建");
            EavesDemo.Backdrop(d);
            EavesDemo.Take("HomeProfiles",new Vector3(5.7f,1.43f,1.65f),new Vector3(2,4,-12),3.48f,1380,724);
            Debug.Log("NaRoom HOME profile PASS rotated box, slope, column, chamfer, concavity, apertures and undo");
        }
    }
}
