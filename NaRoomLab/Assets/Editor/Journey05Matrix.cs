using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Reflection;

namespace NaRoom
{
    public static partial class Journey04
    {
#if !UDONSHARP
        static void SetPose(NaBoxOpening a,bool opened)
        {
            var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            typeof(NaBoxOpening).GetField("phase",flags).SetValue(a,opened?1f:0f);
            typeof(NaBoxOpening).GetMethod("Pose",flags).Invoke(a,null);
            Physics.SyncTransforms();
        }

        public static void Matrix05()
        {
            Begin();
            w.Close();
            NaBoxPrompt.Attach(Camera.main,false);
            var prompt=Camera.main.GetComponent<NaBoxPrompt>();
            int n=0;
            var box=new Layout().Add(0,0,9000,8000);
            var corner=box.walls.First(x=>!x.vertical && x.line==0).start;
            var diag=box.MoveCorner(corner,400,1100);
            var circle=new Layout().CircleRoom(0,0,4000);
            foreach(var basis in new[]{box,diag,circle})
            {
                var edge=basis.walls.First(x=>basis==box?!x.vertical && x.line==0:x.free);
                foreach(Craft craft in Enum.GetValues(typeof(Craft)))
                for(int i=0;i<6;i++)
                {
                    string test=(basis==box?"wall":basis==diag?"diagonal":"arc")+" "+craft+" "+i;
                    bool door=i<2;
                    var f=Fixture.Make(door?FixtureKind.Door:FixtureKind.Window,door?i+1:i-2);
                    f.craft=craft;
                    int at=edge.a+edge.Length/2;
                    var p=basis.PlaceFrame(f,edge.id,at,i==0?1050:1800,door || i==5?2200:1300,door || i==5?0:800);
                    Check(SceneBuilder.EnableOpenings(p)==1,"enable "+test);
                    SceneBuilder.Apply(d,p,"test");
                    var a=d.openingParts.OfType<NaBoxOpening>().Single();
                    Check(a.isWindow!=door && a.first && a.fixedSecond==(basis==circle && !door),test);
                    Physics.SyncTransforms();
                    float h=door || i==5?1.1f:1.45f;
                    var left=at-(a.second?420:0);
                    var loc=edge.OnWall(left);
                    var dir=edge.Direction((left-edge.a)/(double)edge.Length);
                    var pos=new Vector3((float)loc.x*.001f,h,(float)loc.z*.001f);
                    var normal=new Vector3(-(float)dir.z,0,(float)dir.x);
                    Ray ShotFrom(int sign,float dist=1.1f)=>new Ray(pos+sign*dist*normal,-sign*normal);
                    foreach(int side in new[]{1,-1})
                    {
                        Check(prompt.Pick(ShotFrom(side))==a,"closed target "+test+" side "+side);
                        Check(!prompt.Pick(ShotFrom(side,3.5f)),"distance "+test);
                    }
                    Check(Physics.Raycast(ShotFrom(1),out var hit,2,~0,QueryTriggerInteraction.Ignore) &&
                        hit.transform==a.first,"closed body "+test);
                    var rest=a.first.GetComponent<Renderer>().bounds.center;
                    SetPose(a,true);
                    Check(Vector3.Distance(rest,a.first.GetComponent<Renderer>().bounds.center)>.25f,"motion "+test);
                    Check(!Physics.Raycast(ShotFrom(1),out hit,2,~0,QueryTriggerInteraction.Ignore),
                        "clearance "+test+" hit "+hit.transform);
                    Check(!prompt.Pick(ShotFrom(1)),"ghost prompt "+test);
                    SetPose(a,false);
                    Check(Vector3.Distance(rest,a.first.GetComponent<Renderer>().bounds.center)<.0002f,"return "+test);
                    Check(prompt.Pick(ShotFrom(-1))==a,"shut "+test);
                    Undo.ClearAll();
                    n++;
                }
                Debug.Log("VQA matrix "+n);
            }
            var wall=box.walls.First(x=>!x.vertical && x.line==0);
            var keep=Fixture.Make(FixtureKind.Window,1);keep.fixedPanel=true;
            var old=box.PlaceFrame(Fixture.Make(FixtureKind.Door,1),wall.id,1200,1050,2200,0)
                .PlaceFrame(Fixture.Make(FixtureKind.Door,0),wall.id,3400,1200,2200,0)
                .PlaceFrame(keep,wall.id,5500,1200,1300,850)
                .PlaceFrame(Fixture.Make(FixtureKind.Window,0),wall.id,7600,1400,1300,850);
            SceneBuilder.Apply(d,old,"old plan");
            Check(SceneBuilder.UpgradeOpenings()==2 && d.plan.fixtures.Count(x=>x.Operable)==2,"migration");
            Undo.PerformUndo();Check(!d.plan.fixtures.Any(x=>x.Operable),"undo upgrade");
            Undo.PerformRedo();Check(d.plan.fixtures.Count(x=>x.Operable)==2,"redo upgrade");
            Check(SceneBuilder.UpgradeOpenings()==2 && d.openingParts.OfType<NaBoxOpening>().Count()==2,"repeat upgrade");
            var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.position=new Vector3(1.2f,1.1f,-.8f);
            Physics.SyncTransforms();
            Check(!prompt.Pick(new Ray(new Vector3(1.2f,1.1f,-1.8f),Vector3.forward)),"occlusion");
            Debug.Log("VQA PASS "+n+" openings, upgrade, undo, redo, repeat, occlusion");
        }
#endif
    }
}
