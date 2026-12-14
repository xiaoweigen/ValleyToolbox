using System;
using System.Linq;
using System.Collections;
using System.IO;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
public sealed partial class Probe
{
    private const string QCore="(O)local.FishCatchCount_Singularity_Region";
    private static float observedMusic=-1;
    private float priorOptions;
    private object qualityMusic;
    private static void QObserve(object __instance,float __0)
    { if(ReferenceEquals(Game1.musicCategory,__instance)) observedMusic=__0; }
    private void WhaleQuality()
    {
        var music=Feature("RiftMusic");
        var p=Game1.player;
        object Held()=>AccessTools.Field(music,"held").GetValue(null);
        object InspectRow(string name) {
            var m=AuditMenu("BlackHole");
            var row=((IEnumerable)Call(m,"Settings")).Cast<object>().FirstOrDefault(x=>
                (AccessTools.Property(x.GetType(),"Choices").GetValue(x) as string[])?.Any(s=>(s.Contains(name)||s.Contains("高清像素")))==true);
            m.exitThisMenu(false);return row;
        }
        if(state==1)
        {
            Set("AutoQuickSave",false);Set("BlackHoleEnabled",true);Set("BlackHoleScope",0);
            Set("BlackHoleAnimation",0);
            Require(InspectRow("HD pixel art")==null,"detail choice hidden for classic");
            Set("BlackHoleAnimation",3);
            var row=InspectRow("HD pixel art");
            Require(row!=null,"Whale-only quality selector present");
            ((Action<int>)AccessTools.Property(row.GetType(),"Set").GetValue(row))(1);
            Require((bool)Cfg("BlackHoleWhaleHD"),"HD selector updates config");
            var sizeMenu=AuditMenu("BlackHole");
            string size=(string)Call(Feature("PainPointMenu"),"Text","bh.whale.size");
            var slider=((IEnumerable)Call(sizeMenu,"Settings")).Cast<object>().Single(x=>
                (string)AccessTools.Property(x.GetType(),"Title").GetValue(x)==size);
            Require((bool)AccessTools.Property(slider.GetType(),"Slider").GetValue(slider) &&
                (int)AccessTools.Property(slider.GetType(),"Minimum").GetValue(slider)==50 &&
                (int)AccessTools.Property(slider.GetType(),"Maximum").GetValue(slider)==150,"Whale Girl has its independent size slider");
            ((Action<int>)AccessTools.Property(slider.GetType(),"Set").GetValue(slider))(65);
            sizeMenu.exitThisMenu(false);
            Set("BlackHoleMuteMusic",true);Set("BlackHoleAudio",true);
            var watch=new Harmony("local.WhaleMusicProbe");
            var m=AccessTools.Method(Game1.musicCategory.GetType(),"SetVolume");
            Require((bool)AccessTools.Field(music,"ready").GetValue(null) && Harmony.GetPatchInfo(m).Prefixes.Any(x=>x.PatchMethod.DeclaringType==music),"music mixer interceptor registered");
            var prefix=new HarmonyMethod(typeof(Probe),nameof(QObserve));prefix.priority=Priority.Last;
            watch.Patch(m,prefix:prefix);
            qualityMusic=Game1.musicCategory;
            priorOptions=Game1.options.musicVolumeLevel;
            p.CurrentToolIndex=0;p.Items[0]=ItemRegistry.Create(QCore,3);
            Call(black,"ResetReminder");
            Send(SButton.MouseRight);
            Require(Game1.activeClickableMenu is ConfirmationDialog && Session==null && p.Items[0].Stack==3,"actual core right-click prompts without charging");
            Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null && !(bool)Field(Session,"demo") && p.Items[0].Stack==3,"confirmed permanent core is reusable and starts a real cast");
            state=2;return;
        }
        if(state==2)
        {
            if(Session==null)throw new Exception("Cast ended early");
            if((float)Field(Session,"age")<2300f)return;
            var r=Field(Session,"renderer");var s=Field(r,"study");
            var a=((Texture2D[])Field(s,"actors"))[2];
            Require(a.Width==204 && a.Height==260,"HD is a 4x edge-aware texture, not a larger sprite");
            var castHeight=(float)Field(s,"heightAtCast");
            var visibleHeight=(float)AccessTools.Property(s.GetType(),"CharacterHeight").GetValue(s);
            Require(Math.Abs(visibleHeight-castHeight*.168f*.65f)<.001f,"visual scale reached renderer without changing texture resolution");
            var world=(Vector2)Field(r,"ImpactWorld");
            var camera=new Vector2(Game1.viewport.X,Game1.viewport.Y);
            var offset=new Vector2(123,61);
            var f1=(Vector2)Call(s,"ProjectFoot",camera);var f2=(Vector2)Call(s,"ProjectFoot",camera+offset);
            Require(f1+camera==world && f2+camera+offset==world && f1-f2==offset,"camera movement leaves ground anchor unchanged");
            Game1.musicCategory.SetVolume(.37f);
            Require(ReferenceEquals(Held(),qualityMusic) && observedMusic==0 && (float)AccessTools.Field(music,"requested").GetValue(null)==.37f,"vanilla music requests reach mixer at zero during cast");
            Require(Game1.options.musicVolumeLevel==priorOptions && Field(Field(r,"audio"),"opening")!=null,"music slider unchanged while custom effect audio starts");
            Call(black,"Stop",true);
            Require(Held()==null && Math.Abs(observedMusic-.37f)<.0001f,"interruption restores latest music mixer volume immediately");
            Require(Game1.options.musicVolumeLevel==priorOptions,"original player music preference remains untouched");
            Set("BlackHoleWhaleHD",false);Set("BlackHoleMuteMusic",false);
            Call(black,"Demo",AuditMenu("BlackHole"));
            Require(Session!=null && (bool)Field(Session,"demo"),"original pixels and no mute can be selected for demo");
            state=3;return;
        }
        if(state==3 && Session!=null)
        {
            if((float)Field(Session,"age")<2300f)return;
            var r=Field(Session,"renderer");var s=Field(r,"study");
            var a=((Texture2D[])Field(s,"actors"))[2];
            Require(a.Width==51 && a.Height==65,"original pixel art retained as selectable option");
            Game1.musicCategory.SetVolume(.53f);
            Require(Held()==null && Math.Abs(observedMusic-.53f)<.0001f,"disabled mute leaves mixer alone");
            Call(black,"Stop",false);
            Set("BlackHoleMuteMusic",true);
            Call(black,"Demo",AuditMenu("BlackHole"));
            Require(Session!=null,"second menu demo starts for warp cleanup");
            state=4;return;
        }
        if(state==4 && Session!=null && Held()!=null)
        {
            Game1.warpFarmer("FarmHouse",5,5,2);
            state=5;return;
        }
        if(state==6 && Session==null)
        {
            Require(Held()==null && Game1.options.musicVolumeLevel==priorOptions,"normal ending also releases mixer and leaves settings untouched");
            state=-1;Log("PASS");GameRunner.instance.Exit();return;
        }
        if(state==5)
        {
            Require(Session==null && Held()==null && Game1.options.musicVolumeLevel==priorOptions,"warp interruption releases the music mixer");
            Call(black,"Demo",AuditMenu("BlackHole"));
            Require(Session!=null,"final demo starts for normal-ending check");
            state=6;return;
        }
    }
}