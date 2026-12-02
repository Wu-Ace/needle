using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        int eggCount, rollerUses, nextEggGrab;
        bool eggBusy;
        Transform activityModel;
        int eggChestLikes;
        static readonly string[] wheelNames={"Hay grapple","Sheep feast","Tip hopper","Bale shredder","Sheepdog"};
        float spinStarted=-100; int wheelSelection;
        System.Collections.IEnumerator TurnEggWheel(PhysicsPlayerController player,int prize){
            eggBusy=true;spinStarted=Time.time;wheelSelection=prize-2;
            int generation=GiftPileGeneration;
            yield return new WaitForSeconds(1.65f);
            if(generation==GiftPileGeneration && player && !IsVictory) yield return FarmAct(player,prize);
            eggBusy=false;
        }
        private GUIStyle farmActivityLabel;
        private GUIStyle farmActivityBox;
        private static string FarmActivityText(string text) =>
            GameLocalizationSupplement.ForDisplay(text, GameLocalization.CurrentCode);

        void EggWheelHud(){
            farmActivityLabel ??= new GUIStyle(GUI.skin.label);
            farmActivityBox ??= new GUIStyle(GUI.skin.box);
            farmActivityLabel.font = farmActivityBox.font = RailFont(GameLocalization.CurrentCode);
            if (!RecoveryGiftPanel.SideHudHidden)
                GUI.Label(new Rect(20,Screen.height-136,360,24),FarmActivityText(GameLocalization.Format("Like chest: {0} / {1}", eggChestLikes, 200)), farmActivityLabel);
            float t=(Time.time-spinStarted)/1.65f;if(t<0||t>=1)return;
            float cy=Screen.height*.32f,cx=Screen.width*.5f;
            int active=(wheelSelection+Mathf.RoundToInt(20*(1-t)*(1-t)))%5;
            for(int i=0;i<5;i++){float angle=i*Mathf.PI*.4f-Mathf.PI*.5f;
                var rect=new Rect(cx+145*Mathf.Cos(angle)-60,cy+78*Mathf.Sin(angle)-16,120,32);
                GUI.color=i==active?Color.yellow:Color.white;GUI.Box(rect,FarmActivityText(GameLocalization.Text(wheelNames[i])),farmActivityBox);}
            GUI.color=Color.white;
        }
        string activityNotice;
        float activityNoticeEnd;
        void FarmNotice(string text){activityNotice=text;activityNoticeEnd=Time.time+3;}
        void EggControls(PhysicsPlayerController player){
            if(eggCount>=3 && !eggBusy && player.AcceptGameplayInput && Keyboard.current!=null && Keyboard.current.rKey.wasPressedThisFrame){
                eggCount-=3; StartCoroutine(TurnEggWheel(player,Random.Range(2,7)));
            }
        }
        void ResetEggActivity(){
            if(activityModel)Destroy(activityModel.gameObject);
            activityModel=null; eggBusy=false; eggChestLikes=eggCount=rollerUses=0;nextEggGrab=Random.Range(2,5);
        }
        void EggGrab(ulong client){
            if(!ClearingFarm || !TryGetConnectedPlayerServer(client,out var p))return;
            var target=FarmTarget(p);
            if(rollerUses>0){rollerUses--;CollectViewerGiftHayServer(target,12,out _,out _);ChestStrawBurst(target,14,2);}
            if(--nextEggGrab<=0){eggCount++;nextEggGrab=Random.Range(3,7);FarmNotice("Goose egg +1");}
        }
        Vector3 FarmTarget(PhysicsPlayerController p){
            var pos=Vector3.MoveTowards(p.transform.position,DomeCenterWorld,2.5f);
            var delta=Vector3.ProjectOnPlane(pos-DomeCenterWorld,Vector3.up);
            pos=DomeCenterWorld+Vector3.ClampMagnitude(delta,DomeRadius*.83f);
            pos.y=ClearingSurface(pos);return pos;
        }
        static Transform FarmPart(Transform parent,string label,PrimitiveType shape,Vector3 pos,Vector3 scale,string tint){
            var g=GameObject.CreatePrimitive(shape);g.name=label;g.GetComponent<Collider>().enabled=false;
            g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=scale;
            g.GetComponent<Renderer>().sharedMaterial=RecoveryMarketFixtures.Finish(tint);return g.transform;
        }
        static Transform Block(Transform p,string name,float x,float y,float z,float w,float h,float d,string color){
            return FarmPart(p,name,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),color);
        }
        static Transform Beast(Transform root,bool dog,float offset){
            var t=new GameObject(dog?"Sheepdog":"Sheep").transform;t.SetParent(root,false);t.localPosition=Vector3.right*offset;
            string coat=dog?"975F34":"FFF1CD";
            FarmPart(t,"Body",PrimitiveType.Sphere,new Vector3(0,.65f,0),new Vector3(.87f,.87f,1.5f),coat);
            Block(t,"Head",0,.87f,.73f,.45f,.48f,.48f,"514134");
            foreach(int side in new[]{-1,1}){
                Block(t,"Ear",side*.26f,1,.7f,.14f,.25f,.18f,coat);
                Block(t,"Eye",side*.15f,.94f,.98f,.075f,.075f,.04f,"FFF7DC");
                foreach(int end in new[]{-1,1})Block(t,"Hoof",side*.25f,.24f,end*.4f,.13f,.48f,.15f,"544334");
            }return t;
        }
        void StartFarmAct(PhysicsPlayerController p,int kind){StartCoroutine(FarmAct(p,kind));}
        IEnumerator FarmAct(PhysicsPlayerController p,int kind){
            var at=FarmTarget(p);var root=new GameObject(new[]{"Sticky roller","Split sack","Hay grapple","Sheep paddock","Tip hopper","Bale shredder","Sheepdog roundup"}[kind]).transform;
            root.SetParent(transform,true);root.position=at;var dir=Vector3.ProjectOnPlane(DomeCenterWorld-at,Vector3.up).normalized;
            if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
            root.rotation=Quaternion.LookRotation(dir);int generation=GiftPileGeneration;
            bool wheel=kind>=2;if(wheel){eggBusy=true;activityModel=root;}
            var moving=new GameObject("Mechanism").transform;moving.SetParent(root,false);
            var animals=new List<Transform>();var jaws=new List<Transform>();
            FarmNotice(root.name);
            if(kind==0){
                rollerUses+=2;
                FarmPart(moving,"Adhesive drum",PrimitiveType.Cylinder,Vector3.up,new Vector3(.7f,.65f,.7f),"E9C95B").localRotation=Quaternion.Euler(0,0,90);
                Block(moving,"Handle",.73f,.55f,0,.13f,1,.14f,"6A422A");
            }else if(kind==1){
                FarmPart(moving,"Burlap sack",PrimitiveType.Sphere,Vector3.up,new Vector3(.88f,1.1f,.75f),"B48653");
                Block(moving,"Tied neck",0,1.55f,0,.35f,.2f,.34f,"674733");
            }else if(kind==2){
                Block(moving,"Cable",0,4,0,.13f,6,.13f,"555A56");
                Block(moving,"Yellow hub",0,1.6f,0,1.4f,.54f,1.4f,"F6AE34");
                for(int i=0;i<4;i++){
                    var pivot=new GameObject("Articulated jaw").transform;pivot.SetParent(moving,false);pivot.localPosition=Vector3.up*1.45f;pivot.localRotation=Quaternion.Euler(0,90*i,0);jaws.Add(pivot);
                    Block(pivot,"Steel tine",0,-.65f,.95f,.28f,1.45f,.28f,"4B5860");Block(pivot,"Tooth",0,-1.3f,.7f,.3f,.28f,.8f,"E9AA39");
                }
            }else if(kind==3 || kind==6){
                for(int i=0;i<3;i++)animals.Add(Beast(moving,kind==6&&i==2,(i-1)*1.1f));
                if(kind==3){Block(root,"Feed crate",0,.32f,3,1.4f,.64f,.8f,"9C683C");}
            }else{
                Block(moving,"Steel bed",0,1,0,2.8f,.28f,2.5f,"516658");
                foreach(int s in new[]{-1,1})Block(moving,"Sidewall",s*1.3f,1.65f,0,.18f,1.4f,2.5f,"9B4937");
                Block(moving,"Back",0,1.65f,-1.15f,2.7f,1.4f,.2f,"9B4937");
                Block(moving,"Baled straw",0,1.65f,0,2.3f,1.25f,2,"DBC16C");
                if(kind==5)for(int i=0;i<2;i++)FarmPart(moving,"Feed roller",PrimitiveType.Cylinder,new Vector3(0,1+i*.55f,1.28f),new Vector3(.55f,1.35f,.55f),"537575").localRotation=Quaternion.Euler(0,0,90);
            }
            float duration=wheel?3.5f:1.1f;float began=Time.time;int applied=0;
            while(p && root && GiftPileGeneration==generation && !IsVictory){
                float t=Mathf.Clamp01((Time.time-began)/duration);
                if(kind==0)moving.localRotation=Quaternion.Euler(t*200,0,0);
                if(kind==1||kind==4)moving.localRotation=Quaternion.Euler(t*55,0,0);
                if(kind==2){moving.localPosition=Vector3.up*(Mathf.Abs(t-.5f)*5);for(int j=0;j<4;j++)jaws[j].localRotation=Quaternion.Euler(0,j*90,0)*Quaternion.Euler(t*45,0,0);}
                if(animals.Count>0){moving.localPosition=Vector3.forward*(t*5-2);for(int j=0;j<animals.Count;j++){var v=animals[j].localPosition;v.y=.12f*Mathf.Abs(Mathf.Sin(t*30+j));animals[j].localPosition=v;}}
                while(applied<Mathf.FloorToInt(t*8)){
                    int step=applied++;Vector3 spot=at;
                    if(kind==3)spot+=dir*(step*.7f-2);
                    if(kind==5)spot+=root.right*(step-3.5f)*.7f;
                    spot.y=ClearingSurface(spot);
                    if(kind==2||kind==3)RemoveHayCapsuleServer(spot-Vector3.up*(kind==2?3:1.3f),spot+Vector3.up*.4f,kind==2?2.6f:2,p.OwnerClientId);
                    if(kind==1||kind==4||kind==5){AddGiftGroundHayServer(spot,kind==1?4:16000,0,out _);ChestStrawBurst(spot,kind==1?4:35,2);}
                    if(kind==6)p.ServerCommandImpulse(-dir*2.6f+Vector3.up*.12f);
                }
                if(t>=1)break;yield return null;
            }
            if(root)Destroy(root.gameObject);if(wheel&&activityModel==root){eggBusy=false;activityModel=null;}
        }
    }
}
