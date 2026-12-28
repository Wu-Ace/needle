using NeedleInAHaystack;
using UnityEngine;
using System.Collections.Generic;

internal static class SlingArt {
 static readonly int[] thresholds={0,100000,400000,800000,1200000,1550000,1800000};
 static readonly string[] grades={"D","C","B","A","S","SS","SSS"};
 static readonly Dictionary<string,string[]> translations=new Dictionary<string,string[]>();
 internal static string L(int id){
 if(translations.Count==0){foreach(string line in Resources.Load<TextAsset>("SlingChallenge/Locales").text.Trim().Split('\n')){
 var row=line.Trim().Split('|');translations[row[0]]=row;
 }}
 var code=GameLocalization.CurrentCode;
 return (translations.TryGetValue(code,out var rowText)?rowText:translations["en"])[id+1];
 }
 static void Size(Rect r,ref string value,float px){
 var code=GameLocalization.CurrentCode;
 value=GameLocalizationSupplement.ForDisplay(value,code);
 type.font=FarmHudCopy.FontForLocale(GUI.skin.label.font);
 type.fontSize=Mathf.Max(8,Mathf.RoundToInt(px));
 var content=new GUIContent(value);var size=type.CalcSize(content);
 float fit=Mathf.Min(1f,(r.width-4)/Mathf.Max(1,size.x),(r.height-2)/Mathf.Max(1,size.y));
 type.fontSize=Mathf.Max(6,Mathf.FloorToInt(type.fontSize*fit));
 }
 static Dictionary<string,Texture2D> art=new Dictionary<string,Texture2D>();
 static GUIStyle type;
 internal static void Prepare(){foreach(var id in grades)Get(id);foreach(var id in new[]{"ScorePlate","RewardPlate","Ribbon","Chest","Needle","Trophy","Stars","GoldRibbon","Track","FillAligned","Sling"})Get(id);}
 static Texture2D Get(string id){if(!art.TryGetValue(id,out var image)){image=Resources.Load<Texture2D>("SlingChallenge/"+id);art[id]=image;}return image;}
 static void Image(Rect r,string id){var tex=Get(id);if(tex)GUI.DrawTexture(r,tex,ScaleMode.ScaleToFit);}
 internal static void Board(Rect r,string id){var tex=Get(id);if(tex)GUI.DrawTexture(r,tex,ScaleMode.ScaleToFit);}
 static void Ink(Rect r,string value,float px){
 if(type==null)Text(r,"",px);Size(r,ref value,px);type.normal.textColor=new Color(.22f,.10f,.035f);GUI.Label(r,value,type);
 }
 internal static void Text(Rect r,string value,float px){
 if(type==null)type=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false,padding=new RectOffset()};
 Size(r,ref value,px);type.normal.textColor=new Color(.19f,.09f,.035f);
 foreach(var d in outlines)GUI.Label(new Rect(r.position+d*Mathf.Max(1,px*.075f),r.size),value,type);
 type.normal.textColor=new Color(1,.96f,.80f);GUI.Label(r,value,type);
 }
 static readonly Vector2[] outlines={Vector2.left,Vector2.right,Vector2.up,Vector2.down};
 internal static int Rank(int n){int k=0;while(k<6 && n>=thresholds[k+1])k++;return k;}
 internal static float RankProgress(int count){
 int g=Rank(count);return g==6?6f:g+Mathf.InverseLerp(thresholds[g],thresholds[g+1],count);
 }
 static Rect Fit(Rect box,Texture2D tex){
 float scale=Mathf.Min(box.width/tex.width,box.height/tex.height);
 var size=new Vector2(tex.width*scale,tex.height*scale);return new Rect(box.center-size*.5f,size);
 }
 static void Bar(Rect box,float fraction){
 var bg=Get("Track");var fill=Get("FillAligned");if(!bg||!fill)return;
 Rect rail=Fit(box,bg);Image(rail,"Track");
 if(fraction<=0)return;
 // Aligned art shares the track canvas; clip from the painted inner left edge.
 float cutoff=rail.width*Mathf.Lerp(53f/1254f,1201f/1254f,Mathf.Clamp01(fraction));
 GUI.BeginGroup(new Rect(rail.x,rail.y,cutoff,rail.height));
 GUI.DrawTexture(new Rect(Vector2.zero,rail.size),fill,ScaleMode.ScaleToFit);
 GUI.EndGroup();
 }
 internal static float Meter(float x,float top,float k,float f){var r=new Rect(x-74*k,top,148*k,32*k);Bar(r,f);Image(new Rect(r.x-18*k,top,34*k,32*k),"Sling");Text(r,L(0)+"   "+Mathf.FloorToInt(f*100)+"%",13*k);return r.yMax+3*k;}
 internal static void Title(){Text(new Rect(0,Screen.height*.67f,Screen.width,Screen.height*.07f),L(0)+"!",Screen.height*.039f);}
 internal static void Score(int count,bool final,bool record,int chests,int needles,float age,int previousBest,int honor,int displayGrade,float progress){
 float k=Mathf.Min(Screen.width/1050f,Screen.height/615f);float x=Screen.width*.025f,y=Screen.height*(final?.27f:.48f);
 Rect R(float l,float t,float w,float h)=>new Rect(x+l*k,y+t*k,w*k,h*k);
 int g=displayGrade;float pulse=1+.12f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.23f));
 if(!final){
 Image(R(40-39*pulse,43-45*pulse,78*pulse,90*pulse),grades[g]);
 Text(R(75,2,161,47),count.ToString("N0"),34*k);
 Text(R(78,43,153,23),L(7),16*k);
 if(g<6){Bar(R(61,65,139,30),progress);Image(R(201,65,30,30),grades[g+1]);}
 if(previousBest>0)Text(R(67,97,166,22),count>previousBest?L(9):L(8)+"  "+previousBest.ToString("N0"),13*k);
 return;
 }
 Board(R(2,110,233,39),"ScorePlate");
 Image(R(2,0,233,102),grades[g]);
 Image(R(14,76,209,37),"GoldRibbon");Ink(R(24,78,188,31),L(13+g),19*k);
 Text(R(10,110,217,37),count.ToString("N0"),33*k);Text(R(10,145,217,19),L(7),15*k);
 Board(R(2,170,233,39),"RewardPlate");
 Image(R(9,177,32,26),"Chest");Ink(R(40,177,78,25),chests+" "+L(10),13*k);
 Image(R(120,177,29,26),"Needle");Ink(R(148,177,77,25),needles+" "+L(11),13*k);
 Text(R(7,208,223,26),L(honor),12*k);
 if(record){var banner=Fit(R(0,232,235,60),Get("GoldRibbon"));Image(banner,"GoldRibbon");Rect Part(float x,float w)=>new Rect(banner.x+banner.width*x,banner.y+banner.height*.22f,banner.width*w,banner.height*.42f);Image(Part(.16f,.12f),"Trophy");Ink(Part(.29f,.49f),L(9),17*k);}
 else if(previousBest>0)Text(R(8,237,222,28),L(8)+"  "+previousBest.ToString("N0"),17*k);
 }
}
