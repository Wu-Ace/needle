using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ExplosionFlashPresentation : MonoBehaviour
	{
		private const float Lifetime = 0.34f;
		internal const float GiftBlastLifetime = 1.65f;

		private Material material;

		private Transform flash;

		private Transform column;

		private Transform ring;

		private Light flashLight;

		private float startedAt;

		private float radius;

		private Transform[] fireCloud;


		private bool giantBlast;
		internal static void PlayAirstrikeAccent(Vector3 position, float radius, bool giantBlast = false)
		{
			var root = new GameObject("Airstrike fire and smoke");
			root.transform.position = position;
			var accent = root.AddComponent<ExplosionFlashPresentation>();
			accent.giantBlast = giantBlast;
			accent.radius = radius * (giantBlast ? BombFindItem.HayAirstrikeVisualScale : 1f);

			accent.startedAt = Time.unscaledTime;
			var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
			accent.material = new Material(shader) { name = "Airstrike Fire and Smoke" };
			accent.ConfigureTransparentFlashMaterial();
			accent.fireCloud = new Transform[7];
			for (int i = 0; i < accent.fireCloud.Length; i++)
			{
				accent.fireCloud[i] = accent.CreatePrimitive(PrimitiveType.Sphere, "Fire cloud");
			}
			var lightRoot = new GameObject("Airstrike warm light");
			lightRoot.transform.SetParent(root.transform, false);
			lightRoot.transform.localPosition = Vector3.up * (giantBlast ? 1.15f : radius * 0.56f);
			accent.flashLight = lightRoot.AddComponent<Light>();
			accent.flashLight.type = LightType.Point;
			accent.flashLight.color = new Color(1f, 0.54f, 0.22f);
			accent.flashLight.range = radius * 4f;
			accent.flashLight.shadows = LightShadows.None;
			accent.UpdateAirstrikeAccent(0f);
		}

		private void UpdateAirstrikeAccent(float elapsed)
		{
			float duration = giantBlast ? GiftBlastLifetime : 0.94f;
			float progress = Mathf.Clamp01(elapsed / duration);
			float bloomProgress = Mathf.Clamp01(elapsed / 0.94f);
			float bloom = Mathf.Lerp(0.25f, 1f, 1f - Mathf.Pow(1f - bloomProgress, 6f));
			float smoke = Mathf.SmoothStep(0f, 1f, (bloomProgress - 0.20f) / 0.5f);
			Color color = Color.Lerp(new Color(4.2f, 1.32f, 0.17f), new Color(0.17f, 0.11f, 0.09f), smoke);
			color.a = 1f - Mathf.SmoothStep(0f, 1f, (progress - 0.48f) / 0.52f);
			if (giantBlast) color.a *= Mathf.Lerp(0.78f, 0.42f, smoke);
			SetColor(color);
			flashLight.intensity = 54f * Mathf.Pow(1f - bloomProgress, 2.3f);
			for (int i = 0; i < fireCloud.Length; i++)
			{
				float angle = i * Mathf.PI / 3f;
				Vector3 spread = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
				float outer = i == 0 ? 0f : 0.48f * bloom;
				float rise = (i == 0 ? 0.6f : 0.3f + (i % 3) * 0.13f) + progress * 0.8f;
				if (giantBlast)
				{
					float visualRadius = Mathf.Clamp(radius * 0.16f, 12f, 26f);
					float width = visualRadius * bloom * (i == 0 ? 1.6f : 0.85f + i % 3 * 0.13f);
					float height = width * (i == 0 ? 0.96f : 0.72f + i % 3 * 0.1f);
					Vector3 offset = spread * (visualRadius * outer);
					float lift = smoke * visualRadius * (i == 0 ? 0.52f : 0.23f + i % 3 * 0.08f);
					fireCloud[i].localPosition = offset + Vector3.up * (height * 0.46f + 0.08f + lift);
					fireCloud[i].localScale = new Vector3(width, height, width);
				}
				else
				{
					fireCloud[i].localPosition = radius * (spread * outer + Vector3.up * rise);
					fireCloud[i].localScale = radius * bloom * (i == 0 ? 1.55f : 0.92f) * new Vector3(1f, 1.18f, 1f);
				}
			}
			if (elapsed >= duration) Destroy(gameObject);
		}

		private void OnDestroy()
		{
			if (material) Destroy(material);


		}

		internal static void Play(Vector3 position, float blastRadius)
		{
			GameObject obj = new GameObject("Explosion Flash Presentation");
			obj.transform.position = position;
			obj.AddComponent<ExplosionFlashPresentation>().Build(Mathf.Max(1f, blastRadius));
		}

		private void Build(float blastRadius)
		{
			radius = blastRadius;
			startedAt = Time.unscaledTime;
			Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
			material = new Material(shader)
			{
				name = "Transient Explosion White"
			};
			ConfigureTransparentFlashMaterial();
			SetColor(new Color(6f, 5.8f, 5.3f, 1f));
			flash = CreatePrimitive(PrimitiveType.Sphere, "Flash");
			column = CreatePrimitive(PrimitiveType.Cylinder, "White Column");
			ring = CreatePrimitive(PrimitiveType.Cylinder, "Shock Ring");
			flashLight = base.gameObject.AddComponent<Light>();
			flashLight.type = LightType.Point;
			flashLight.color = new Color(1f, 0.94f, 0.8f);
			flashLight.range = radius * 2.4f;
			flashLight.intensity = 11f;
			flashLight.shadows = LightShadows.None;
		}

		private Transform CreatePrimitive(PrimitiveType type, string objectName)
		{
			GameObject obj = GameObject.CreatePrimitive(type);
			obj.name = objectName;
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			Collider visualCollider = obj.GetComponent<Collider>();
			visualCollider.enabled = false;
			Object.Destroy(visualCollider);
			Renderer component = obj.GetComponent<Renderer>();
			component.sharedMaterial = material;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			return obj.transform;
		}

		private void Update()
		{
			float elapsed = Time.unscaledTime - startedAt;
			if (fireCloud != null)
			{
				UpdateAirstrikeAccent(elapsed);
				return;
			}
			float num = Mathf.Clamp01(elapsed / Lifetime);
			float t = 1f - Mathf.Pow(1f - num, 4f);
			float num2 = Mathf.Lerp(radius * 2f, radius * 2.8f, t);
			flash.localScale = Vector3.one * num2;
			column.localPosition = Vector3.up * Mathf.Lerp(0.6f, radius * 0.9f, num);
			column.localScale = new Vector3(Mathf.Lerp(0.35f, radius * 0.24f, num), Mathf.Lerp(0.5f, radius * 0.9f, num), Mathf.Lerp(0.35f, radius * 0.24f, num));
			float num3 = Mathf.Lerp(0.4f, radius * 3.2f, num);
			ring.localPosition = Vector3.up * 0.08f;
			ring.localScale = new Vector3(num3, 0.018f, num3);
			float num4 = ((num <= 0.18f) ? 1f : Mathf.Pow(1f - Mathf.InverseLerp(0.18f, 1f, num), 2f));
			SetColor(new Color(6f * num4, 5.8f * num4, 5.3f * num4, num4));
			if (flashLight != null)
			{
				flashLight.intensity = 11f * Mathf.Pow(1f - num, 3f);
			}
			if (!(num < 1f))
			{
				Object.Destroy(base.gameObject);
			}
		}

		private void SetColor(Color color)
		{
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
			if (material.HasProperty("_EmissionColor"))
			{
				material.EnableKeyword("_EMISSION");
				material.SetColor("_EmissionColor", color);
			}
		}

		private void ConfigureTransparentFlashMaterial()
		{
			material.renderQueue = 3000;
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
		}
	}
}

namespace NeedleInAHaystack.Gameplay
{
    internal sealed class HotPotatoShockwave : MonoBehaviour
    {
        const int Segments=128;
        const float Lifetime=1.05f;
        float started, extent;
        Mesh mesh;
        readonly Vector3[] vertices=new Vector3[Segments*5];
        readonly Color[] colors=new Color[Segments*5];
        static readonly float[] radii={.55f,.70f,.84f,.92f,1f};
        static readonly Color[] bands={
            new Color(1,.16f,0,0),new Color(1,.24f,.008f,.96f),
            new Color(1,.88f,.31f,1),new Color(1,.47f,.025f,1),new Color(1,.12f,0,0)
        };
        internal static void Play(Vector3 origin,float radius){
            var obj=new GameObject("Hot Potato shockwave");
            obj.transform.position=origin+Vector3.up*.12f;
            var wave=obj.AddComponent<HotPotatoShockwave>();
            wave.extent=radius;
            wave.started=Time.unscaledTime;
            wave.mesh=new Mesh{name="Hot Potato fire front"};
            var indices=new int[Segments*24];
            int k=0;
            for(int i=0;i<Segments;i++){
                for(int band=0;band<4;band++){
                    int a=i*5+band,b=((i+1)%Segments)*5+band;
                    indices[k++]=a;indices[k++]=b;indices[k++]=a+1;
                    indices[k++]=a+1;indices[k++]=b;indices[k++]=b+1;
                }
            }
            wave.Draw(0);
            wave.mesh.triangles=indices;
            obj.AddComponent<MeshFilter>().sharedMesh=wave.mesh;
            var renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=GiftCastArt.Ink;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }
        void Draw(float t){
            float distance=Mathf.Lerp(.5f,extent,1-(1-t)*(1-t));
            float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,1,t));
            for(int i=0;i<Segments;i++){
                float a=2*Mathf.PI*i/Segments;
                float flame=.5f+.5f*Mathf.Sin(a*13+2*Mathf.Sin(a*5)-t*6);
                for(int band=0;band<5;band++){
                    int n=i*5+band;
                    float radius=distance*(radii[band]+(.032f+.025f*(4-band))*flame);
                    vertices[n]=new Vector3(Mathf.Cos(a)*radius,.08f+.46f*flame*(1-band*.23f),Mathf.Sin(a)*radius);
                    var color=bands[band];color.a*=fade;colors[n]=color;
                }
            }
            mesh.vertices=vertices;mesh.colors=colors;mesh.RecalculateBounds();
        }
        void Update(){
            float t=(Time.unscaledTime-started)/Lifetime;
            if(t>=1){Destroy(gameObject);return;}
            Draw(t);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}

namespace NeedleInAHaystack.Gameplay
{
    internal sealed class PotatoWarning : MonoBehaviour
    {
        Transform marker;
        Renderer shell;
        Vector3 baseScale;
        Color original;
        MaterialPropertyBlock tint;
        LineRenderer outer;
        internal static Vector3 Ground(Vector3 position, Terrain[] terrains = null)
        {
            foreach(var terrain in terrains ?? Terrain.activeTerrains){
                if (!terrain) continue;
                var local=position-terrain.transform.position;
                var size=terrain.terrainData.size;
                if(local.x>=0 && local.z>=0 && local.x<=size.x && local.z<=size.z){
                    position.y=terrain.SampleHeight(position)+terrain.transform.position.y+.12f;
                    return position;
                }
            }
            if(Physics.Raycast(position+Vector3.up*.1f,Vector3.down,out var hit,100f,~0,QueryTriggerInteraction.Ignore)) position.y=hit.point.y+.12f;
            return position;
        }
        internal static void MatchBombDiameter(Transform bomb, PhysicsPlayerController target)
        {
            var controller = target.GetComponentInChildren<CharacterController>();
            float diameter = Mathf.Max(1.8f, controller ? controller.bounds.size.y : 1.8f) * 1.5f;
            float width = 0f;
            foreach (var mesh in bomb.GetComponentsInChildren<MeshRenderer>())
                if (mesh.enabled) width = Mathf.Max(width, mesh.bounds.size.x, mesh.bounds.size.z);
            if (width > .001f) bomb.localScale *= diameter / width;
        }

        internal static void PlayDetonation(Vector3 center, float radius, float sizeMultiplier, bool onGround, bool mushroomCloud = true)
        {
            if (onGround) center = Ground(center);
            HotPotatoShockwave.Play(center, radius);
            PotatoCloud.ThrowDebris(center, sizeMultiplier);
            PotatoCloud.Play(center, radius, mushroomCloud);
            GameplayVfxRouter.Play(GameplayVfxEvent.ShovelHarvestChaff, center + Vector3.up * .45f, Vector3.up, 2.4f);
        }

        static LineRenderer Arc(Transform parent,float radius,float from,float to,float width,Color color,int count){
            var line=GiftCastArt.Line(parent,color,width,count);
            for(int i=0;i<count;i++){
                float a=Mathf.Lerp(from,to,i/(count-1f))*Mathf.Deg2Rad;
                line.SetPosition(i,new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));
            }
            return line;
        }
        internal void Draw(Transform visual,float t,float radius,float maxGrowth = 1.48f){
            if(!marker){
                baseScale=visual.localScale;
                marker=new GameObject("Hot Potato danger zone").transform;
                Color amber=new Color(1,.32f,.015f,.94f);
                outer=Arc(marker,radius,0,360,.17f,amber,97);
                Arc(marker,radius*.98f,0,360,.36f,new Color(1,.18f,0,.28f),97);
                for(int i=0;i<4;i++) Arc(marker,radius*.25f,i*90+6,i*90+79,.13f,amber,18);
                float largest=0;
                foreach(var r in visual.GetComponentsInChildren<MeshRenderer>()){
                    var size=r.bounds.size;
                    float width=Mathf.Min(size.x,size.y,size.z);
                    if(r.enabled && width>largest){largest=width;shell=r;}
                }
                if(shell){
                    original=shell.sharedMaterial.color;
                    tint=new MaterialPropertyBlock();
                }
            }
            visual.localScale=baseScale*Mathf.Min(maxGrowth,1+.48f*t*t);
            marker.position=Ground(transform.position);
            outer.widthMultiplier=.14f+.09f*t*(1+Mathf.Sin(t*40));
            if(!shell)return;
            var red=Color.Lerp(original,new Color(1,.018f,.008f),Mathf.Sqrt(t));
            shell.GetPropertyBlock(tint); tint.SetColor("_BaseColor",red); tint.SetColor("_Color",red); shell.SetPropertyBlock(tint);
        }
        void OnDestroy(){if(marker)Destroy(marker.gameObject);}
    }
    internal sealed class PotatoCloud : MonoBehaviour
    {
        static Sprite[] frames;
        static UnityEngine.Networking.UnityWebRequest cloudRequest;

        internal static bool PrewarmStep()
        {
            if (cloudRequest == null)
            {
                if (frames != null) return true;
                string path = System.IO.Path.Combine(GiftCastArt.Folder, "HotPotatoCloud.png");
                if (!System.IO.File.Exists(path)) return true;
                cloudRequest = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(new System.Uri(path).AbsoluteUri);
                cloudRequest.SendWebRequest();
                return false;
            }
            if (!cloudRequest.isDone) return false;
            using (var request = cloudRequest)
            {
                cloudRequest = null;
                if (request.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    var atlas = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
                    if (frames != null) Destroy(atlas);
                    else BuildFrames(atlas);
                }
                else Debug.LogWarning("[PotatoCloud] Atlas prewarm failed: " + request.error);
            }
            return true;
        }

        static void BuildFrames(Texture2D atlas)
        {
            frames = new Sprite[72];
            for (int i = 0; i < 72; i++)
                frames[i] = Sprite.Create(atlas, new Rect(i % 9 * 352, (7 - i / 9) * 325, 352, 325), new Vector2(.5f, 0), 100, 0, SpriteMeshType.FullRect);
        }

        static void EnsureFrames()
        {
            if (frames != null) return;
            string path = System.IO.Path.Combine(GiftCastArt.Folder, "HotPotatoCloud.png");
            if (!System.IO.File.Exists(path)) return;
            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            atlas.LoadImage(System.IO.File.ReadAllBytes(path));
            BuildFrames(atlas);
        }

        SpriteRenderer display;
        float start;
        // Configure an isolated copy before Awake so the original black smoke mesh is retained.
        static ParticleSystem OriginalBurst(string key,Vector3 origin){
            var source=Resources.Load<ParticleSystem>("VFX/Gameplay/"+key);
            if(!source)return null;
            var holder=new GameObject("Hot Potato "+key);
            holder.SetActive(false);
            holder.transform.position=origin;
            var particles=Instantiate(source,holder.transform,false);
            particles.name="Potato "+key;
            holder.SetActive(true);
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            Destroy(holder,4f);
            return particles;
        }
        internal static void ThrowDebris(Vector3 origin,float radiusScale){
            var p=OriginalBurst("ExplosionDebris",origin+Vector3.up*.5f);
            if(!p)return;
            p.transform.localScale*=Mathf.Clamp(radiusScale,.25f,10f);
            var main=p.main;
            var size=main.startSize;
            main.startSize=new ParticleSystem.MinMaxCurve(size.constantMin*3,size.constantMax*3);
            var emission=p.emission;
            var burst=emission.GetBurst(0);
            int count=Mathf.RoundToInt(burst.count.constant*2);
            burst.count=count;
            main.maxParticles=Mathf.Max(main.maxParticles,count);
            emission.SetBurst(0,burst);
            p.Play(false);
        }
        static float originalSmokeWidth;
        static void ReleaseSmoke(Vector3 origin,float cloudScale){
            var prefab=Resources.Load<AuthoredParticleBurst>("VFX/Gameplay/ExplosionSmoke");
            if(!prefab)return;
            // Awake prepares exactly the same effect as the normal explosion pool.
            var smoke=Instantiate(prefab);
            smoke.name="Hot Potato original explosion smoke";

            if(originalSmokeWidth<=0){
                smoke.Play(origin,Vector3.up,1,1);
                originalSmokeWidth=MeasureSmokeWidth(smoke);
            }
            float targetWidth=3.48f*cloudScale;
            smoke.Play(origin,Vector3.up,targetWidth/originalSmokeWidth,1);
            foreach(var system in smoke.GetComponentsInChildren<ParticleSystem>()){
                system.Simulate(.36f,false,false,true);
                system.Play(false);
            }
            Destroy(smoke.gameObject,8f);
        }
        static float MeasureSmokeWidth(AuthoredParticleBurst smoke){
            var systems=smoke.GetComponentsInChildren<ParticleSystem>();
            float widest=0;
            // Sample the original animation at unit scale. Preserve its natural aspect ratio.
            for(int step=0;step<24;step++){
                float left=float.PositiveInfinity,right=float.NegativeInfinity;
                foreach(var system in systems){
                    system.Simulate(.1f,false,false,true);
                    var renderer=system.GetComponent<ParticleSystemRenderer>();
                    if(!renderer || !renderer.enabled || system.particleCount==0)continue;
                    var points=new ParticleSystem.Particle[system.particleCount];
                    int count=system.GetParticles(points);
                    bool local=system.main.simulationSpace==ParticleSystemSimulationSpace.Local;
                    for(int n=0;n<count;n++){
                        var p=points[n];
                        float x=local?system.transform.TransformPoint(p.position).x:p.position.x;
                        float radius=.5f*p.GetCurrentSize3D(system).x*Mathf.Abs(system.transform.lossyScale.x);
                        left=Mathf.Min(left,x-radius);right=Mathf.Max(right,x+radius);
                    }
                }
                widest=Mathf.Max(widest,right-left);
            }
            return Mathf.Max(.1f,widest);
        }
        internal static void Play(Vector3 origin,float radius,bool mushroomCloud = true){
            SahurImpactFeedback.BlastShake();
            float cloudScale=3f*Mathf.Clamp(radius*.38f,1.8f,3f);
            ReleaseSmoke(origin,cloudScale);
            if (!mushroomCloud) return;
            EnsureFrames();
            if(frames==null)return;
            var obj=new GameObject("Hot Potato mushroom cloud");
            obj.transform.position=origin;
            obj.transform.localScale=Vector3.one*cloudScale;
            var cloud=obj.AddComponent<PotatoCloud>();
            cloud.display=obj.AddComponent<SpriteRenderer>(); cloud.display.sprite=frames[0]; cloud.start=Time.unscaledTime;
        }
        void LateUpdate(){
            int frame=Mathf.FloorToInt((Time.unscaledTime-start)*30);
            if(frame>=frames.Length){display.enabled=false;Destroy(gameObject);return;}
            display.sprite=frames[frame];
            var cam=Camera.main;
            if(cam)transform.rotation=Quaternion.LookRotation(cam.transform.forward,cam.transform.up);
        }
    }
}

