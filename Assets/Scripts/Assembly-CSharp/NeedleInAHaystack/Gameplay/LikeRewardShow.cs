using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        static readonly int[] wheelIds={2,4,5};
        int chestInputFrame=-1;
        bool wheelHelp;
        float spinAt=float.NegativeInfinity;
        static Mesh crateMesh;
        static Material crateMaterial;
        static readonly Texture2D[] dancers=new Texture2D[8];
        static AudioClip fanfare;
        static string ArtPath(string file) => Path.Combine(Application.streamingAssetsPath,"LikeRewards",file);
        static Texture2D RewardImage(string file){
            var image=new Texture2D(2,2); ImageConversion.LoadImage(image,File.ReadAllBytes(ArtPath(file)));return image;
        }
        void DressChest(Transform likeChest){
            if(!crateMesh){
                using var r=new BinaryReader(File.OpenRead(ArtPath("crate.bin")));
                var v=new Vector3[96];var normals=new Vector3[96];var uv=new Vector2[96];
                Vector3 ReadVector()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                for(int i=0;i<v.Length;i++){v[i]=ReadVector();normals[i]=ReadVector();uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());}
                var triangles=new int[132];for(int i=0;i<triangles.Length;i++)triangles[i]=r.ReadUInt16();
                crateMesh=new Mesh{vertices=v,normals=normals,uv=uv,triangles=triangles};
                crateMaterial=new Material(RecoveryMarketFixtures.Finish("FFFFFF")){mainTexture=RewardImage("crate.png")};
                if(crateMaterial.HasProperty("_BaseMap"))crateMaterial.SetTexture("_BaseMap",crateMaterial.mainTexture);
            }
            likeChest.gameObject.AddComponent<MeshFilter>().sharedMesh=crateMesh;
            likeChest.gameObject.AddComponent<MeshRenderer>().sharedMaterial=crateMaterial;
            likeChest.localScale=new Vector3(.058f,.043f,.05f);
        }
        IEnumerator ShortChest(PhysicsPlayerController player,Vector3 at,int result){
            if(result==2){yield return GrowChestHay(at);yield break;}
            bool pig=result==0;
            var prefab=Resources.Load<GameObject>(pig?"Wildlife/Pig":"BuriedFinds/Dynamite");
            if(!prefab)yield break;
            var visual=new GameObject(pig?"Charging chest pig":"Chest dynamite").transform;
            visual.SetParent(transform,false);
            var model=prefab.transform.Find(pig?"VisualRoot":"Visual");
            if(model)Instantiate(model,visual,false);
            else foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>(true)){
                var renderer=mf.GetComponent<MeshRenderer>();if(!renderer)continue;
                var part=new GameObject(mf.name).transform;part.SetParent(visual,false);
                part.localPosition=prefab.transform.InverseTransformPoint(mf.transform.position);
                part.localRotation=Quaternion.Inverse(prefab.transform.rotation)*mf.transform.rotation;
                part.localScale=mf.transform.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
            }
            int generation=GiftPileGeneration;
            var dir=Vector3.ProjectOnPlane(player.transform.position-at,Vector3.up).normalized;
            if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
            visual.rotation=Quaternion.LookRotation(dir);
            Vector3 end=at+dir*3; if(TerrainSandService.TryGetTerrainHeight(end,out float ground))end.y=ground;
            if(pig){
                // Centre the original visual on its ground contact point before testing its snout.
                visual.position=at;
                var parts=visual.GetComponentsInChildren<Renderer>();
                var bounds=new Bounds(at,Vector3.zero);
                if(parts.Length>0){
                    bounds=parts[0].bounds;
                    foreach(var part in parts)bounds.Encapsulate(part.bounds);
                    var offset=at-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                    visual.GetChild(0).position+=offset;
                }
                Vector3 from=at-dir*.6f;
                for(float t=0;t<1;t+=Time.deltaTime/.17f){
                    visual.position=Vector3.Lerp(at,from,t)+Vector3.up*(.2f*Mathf.Sin(Mathf.PI*t));yield return null;
                }
                var capsule=player.GetComponent<CapsuleCollider>();
                for(float t=0;t<4f;t+=Time.deltaTime){
                    if(!player||generation!=GiftPileGeneration||IsVictory){Destroy(visual.gameObject);yield break;}
                    var feet=player.transform.position;
                    var delta=Vector3.ProjectOnPlane(feet-visual.position,Vector3.up);
                    if(delta.sqrMagnitude>.001f)dir=delta.normalized;
                    visual.rotation=Quaternion.LookRotation(dir);
                    var gap=feet-visual.position;
                    float speed=14f;
                    if(Mathf.Abs(gap.y)>.65f || visual.position.y>at.y+.65f){
                        float targetSpeed=player.Body ? player.Body.linearVelocity.magnitude : 0f;
                        speed=Mathf.Max(speed,targetSpeed+10f+gap.magnitude*3f);
                        float pitch=Mathf.Clamp(Mathf.Atan2(gap.y,delta.magnitude)*Mathf.Rad2Deg,-40f,40f);
                        visual.rotation*=Quaternion.Euler(-pitch,0,0);
                    }
                    var next=Vector3.MoveTowards(visual.position,feet,Time.deltaTime*speed);
                    visual.position=next;
                    var nose=next+Vector3.up*.42f+dir*.42f;
                    if((capsule && (capsule.ClosestPoint(nose)-nose).sqrMagnitude<.3f*.3f) ||
                       (feet-next).sqrMagnitude<.48f*.48f){
                        var vitals=player.GetComponent<PlayerVitals>();
                        var backward=Vector3.ProjectOnPlane(-(player.ServerViewRotation*Vector3.forward),Vector3.up);
                        if(!vitals || vitals.TryChestPigStrikeServer(backward.sqrMagnitude>.01f?backward.normalized:-player.transform.forward))break;
                    }
                    yield return null;
                }
                var contact=visual.position;end=contact+dir*2.4f;
                visual.rotation=Quaternion.LookRotation(dir);
                end.y=at.y;
                if(TerrainSandService.TryGetTerrainHeight(end,out float floor))end.y=floor;
                for(float t=0;t<1;t+=Time.deltaTime/.43f){visual.position=Vector3.Lerp(contact,end,t);yield return null;}
                if(generation==GiftPileGeneration&&!IsVictory)
                    RuntimeNetworkSpawner.SpawnServer(prefab,end+Vector3.up*.34f,visual.rotation,actor=>actor.GetComponent<PigNpcItem>().ConfigureChestCarryPigServer(end,Random.Range(1,int.MaxValue)));
            }else{
                visual.localScale *= 10f;
                visual.position = at;
                var parts = visual.GetComponentsInChildren<MeshRenderer>();
                var bounds = new Bounds(at, Vector3.zero);
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                visual.position += Vector3.up * (at.y - bounds.min.y + .05f);
                var tint = new MaterialPropertyBlock();
                var albedo = Resources.Load<Texture2D>("BuriedFinds/ChestDynamiteAlbedo");
                foreach (var part in parts) {
                    part.GetPropertyBlock(tint);
                    if (albedo) {
                        tint.SetTexture("_BaseMap", albedo);
                        tint.SetTexture("_MainTex", albedo);
                    }
                    part.SetPropertyBlock(tint);
                }
                var caption = new GameObject("Chest dynamite countdown").AddComponent<TextMesh>();
                caption.transform.SetParent(visual, true);
                caption.transform.position = new Vector3(bounds.center.x, at.y + bounds.size.y + .35f, bounds.center.z);
                caption.anchor = TextAnchor.MiddleCenter;
                caption.fontSize = 64;
                caption.characterSize = .08f;
                float deadline = Time.time + 3f;
                while (Time.time < deadline) {
                    if (!player || generation != GiftPileGeneration || IsPileResetting || IsVictory) {
                        Destroy(visual.gameObject);
                        yield break;
                    }
                    float remaining = deadline - Time.time;
                    caption.text = Mathf.CeilToInt(remaining).ToString();
                    if (player.ViewCamera) caption.transform.rotation = player.ViewCamera.transform.rotation;
                    Color color = Color.Lerp(Color.white, new Color(1f, .65f, .65f), Mathf.PingPong(remaining * 3f, 1f));
                    foreach (var part in parts) {
                        part.GetPropertyBlock(tint);
                        tint.SetColor("_BaseColor", color);
                        tint.SetColor("_Color", color);
                        part.SetPropertyBlock(tint);
                    }
                    yield return null;
                }
                if (!player || generation != GiftPileGeneration || IsPileResetting || IsVictory) {
                    Destroy(visual.gameObject);
                    yield break;
                }
                GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion,at);
                ExplosionFlashPresentation.Play(at,3);
                GameplayVfxRouter.PlayScaled(GameplayVfxEvent.ExplosionDebris,at,Vector3.up,1,1);
                const float blastRadius = 2.8f;
                int cleared = RemoveHayCapsuleServer(at-Vector3.up,at+Vector3.up,blastRadius,player.OwnerClientId);
                if (cleared > 0) DigOddity.OnBlastClear(at);
                PlayerVitals.ApplyLethalBlastServer(gameObject.scene, at, blastRadius);
                LivingExplosionDamage.ApplyFarmPrizeServer(gameObject.scene, at, blastRadius);
            }
            Destroy(visual.gameObject);
        }
        internal Vector3 GetPrizeBaleLanding()
        {
            Vector3 landing = DomeCenterWorld;
            landing.y = ClearingSurface(landing);
            return landing;
        }

        internal void LandPrizeBale(Vector3 landing)
        {
            AddGiftGroundHayServer(landing, 180000, 180000, out _, bundleEdge: 3, heapSpread: 2.5f, looseAsPile: true);
            ChestStrawBurst(landing, 110, 5);
        }

        IEnumerator DropPrizeBale(PhysicsPlayerController player){
            var at=FarmTarget(player);var root=new GameObject("Giant prize bale").transform;
            root.SetParent(transform,true);
            Block(root,"Pressed straw",0,0,0,4,2.8f,3,"DCB55B");
            foreach(float x in new[]{-1.15f,1.15f})Block(root,"Twine",x,0,0,.09f,2.86f,3.06f,"805E32");
            int generation=GiftPileGeneration;
            for(float t=0;t<1;t+=Time.deltaTime/4.25f){
                if(generation!=GiftPileGeneration||IsVictory){Destroy(root.gameObject);yield break;}
                root.position=at+Vector3.up*(1.4f+15*(1-t*t));yield return null;
            }
            AddGiftGroundHayServer(at,180000,180000,out _,bundleEdge:3,heapSpread:2.5f,looseAsPile:true);
            ChestStrawBurst(at,110,5);Destroy(root.gameObject);
        }
        private AudioSource wheelAudio;

        void PrepareWheelAudio(){
            if(!fanfare){
                const int rate=22050; float[] notes={523,659,784,1047,880,784,988,1047};
                var samples=new float[rate*2];for(int i=0;i<samples.Length;i++){
                    float t=(float)i/rate, phase=t%.25f, hz=notes[(int)(t*4)%8];
                    samples[i]=Mathf.Min(1,phase*120)*Mathf.Exp(-phase*10)*(.24f*Mathf.Sin(2*Mathf.PI*hz*t)+.1f*Mathf.Sin(2*Mathf.PI*hz*.5f*t));
                }
                fanfare=AudioClip.Create("Farm fair fanfare",samples.Length,1,rate,false);fanfare.SetData(samples,0);
            }
            wheelAudio = gameObject.AddComponent<AudioSource>();
            wheelAudio.playOnAwake = false;
            wheelAudio.spatialBlend = 0f;
        }

        void WheelMusic(){
            if (!wheelAudio) PrepareWheelAudio();
            wheelAudio.PlayOneShot(fanfare);
        }
        void PrizeWheelHud(float scale){
            float elapsed=Time.time-spinAt;
            bool spinning=elapsed<2.35f;
            float w=Screen.width/scale,h=Screen.height/scale;
            void Label(Rect rect,string value,int size,Color color){
                value = FarmActivityText(value);
                var style=new GUIStyle(GUI.skin.label){font=RailFont(GameLocalization.CurrentCode),alignment=TextAnchor.MiddleCenter,fontSize=size,fontStyle=FontStyle.Bold,richText=true};
                style.normal.textColor=Color.black; GUI.Label(new Rect(rect.x+2,rect.y+2,rect.width,rect.height),value,style);
                style.normal.textColor=color;GUI.Label(rect,value,style);
            }
            int seconds = WheelCooldown;
            var drum = RecoveryMarketFixtures.Drum;
            var cam = Camera.main;
            if (!spinning && nearDrawShop && seconds > 0 && drum && cam)
            {
                Vector3 face = drum.TransformPoint(Vector3.back * .16f);
                Vector3 center = cam.WorldToScreenPoint(face);
                if (center.z > cam.nearClipPlane)
                {
                    Vector3 rim = cam.WorldToScreenPoint(face + drum.parent.right * (1.69f * drum.lossyScale.x));
                    float width = Mathf.Abs(rim.x - center.x) * 1.9f / scale;
                    var rect = new Rect(center.x / scale - width / 2, (Screen.height - center.y) / scale - width / 4, width, width / 2);
                    Label(rect, $"{seconds / 60:00}:{seconds % 60:00}", Mathf.Max(1, Mathf.FloorToInt(width * .30f)), Color.white);
                }
                return;
            }
            if(!spinning&&!wheelHelp){
                if(Time.unscaledTime<LikeToastUntil && drawCredits>0){
                    var card=new Rect(w*.5f-222,h*.29f,444,98);
                    void Panel(Rect box,Color tint,float radius){
                        GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,Vector4.zero,Vector4.one*radius);
                    }
                    Panel(card,new Color32(205,156,77,255),14);
                    Panel(new Rect(card.x+2,card.y+2,440,94),new Color32(54,38,26,250),12);
                    Label(new Rect(card.x,card.y+9,444,40),GameLocalization.Text("The audience invites you to spin!"),28,new Color32(255,224,163,255));
                    Label(new Rect(card.x,card.y+51,444,33),GameLocalization.Text("Running to the wheel"),19,Color.white);
                }
                if(!nearDrawShop)return;
            }
            float cx=w*.5f,cy=h*.5f,r=174;
            float guideX=cx+r+14;
            float guideWidth=Mathf.Min(266,w-guideX-8);
            if(guideWidth<190){guideWidth=Mathf.Min(390,w-16);guideX=(w-guideWidth)*.5f;}
            float guideY=guideWidth>=300 || guideX<cx ? 8 : cy-90;
            for(int i=0;i<wheelIds.Length;i++){
                int id=wheelIds[i];
                var row=new Rect(guideX,guideY+i*55,guideWidth,52);
                GUI.Box(row,GUIContent.none);
                var icon=RecoveryMarketFixtures.PrizeIcon(id);
                if(icon)GUI.DrawTexture(new Rect(row.x+4,row.y+7,38,38),icon,ScaleMode.ScaleToFit);
                Label(new Rect(row.x+45,row.y+2,row.width-50,48),RecoveryMarketFixtures.PrizeDescription(id),15,Color.white);
            }
            if(!wheelHelp && !spinning)return;
            int frame=(int)(Time.unscaledTime*9)%8;
            if(!dancers[frame])dancers[frame]=RewardImage("dance"+frame+".png");
            GUI.DrawTexture(new Rect(cx-66,cy+r,132,132),dancers[frame]);
            if(!spinning)Label(new Rect(0,cy+r+125,w,44),GameLocalization.Text("[E] Spin once"),24,Color.white);

        }
    }
}
