using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;

public sealed partial class Probe
{
    private readonly List<(Point Tile,string Seed,Crop Crop,bool Ripe,bool Protected)> cropMatrix=new();
    private int comparisonDay;
    private readonly (string Seed,bool Ripe,bool Protect)[] cropCases={
        ("BroccoliSeeds",true,false),("CarrotSeeds",true,false),("SummerSquashSeeds",true,false),("PowdermelonSeeds",true,false),
        ("472",true,false),("481",true,false),("499",true,false),("433",true,false),("427",true,false),("427",true,false),("486",true,false),
        ("BroccoliSeeds",false,false),("BroccoliSeeds",true,true),("474",false,false)
    };
    private void CropMatrix()
    {
        if(!Context.IsPlayerFree)return;
        var farm=Game1.currentLocation;var p=Game1.player;
        if(state==1)
        {
            comparisonDay=Game1.dayOfMonth;
            Record("save", $"year={Game1.year} day={comparisonDay} season={Game1.currentSeason}");
            foreach(var k in new[]{"AutoQuickSave","BlackHoleDestroy","BlackHoleCollectDrops","BlackHolePickForage","BlackHoleShowEffects","BlackHoleGround","BlackHoleAutoClaim","BlackHoleConfirmEveryUse"})Set(k,false);
            Set("BlackHoleEnabled",true);Set("BlackHoleHarvestCrops",true);Set("BlackHoleScope",0);Set("BlackHoleAll",false);
            p.modData.Remove(QueueId);
            p.MaxItems=36;
            p.Items.OverwriteWith(Enumerable.Repeat<Item>(null,p.MaxItems).ToList());
            int n=0;
            foreach(var e in cropCases)
            {
                var at=p.TilePoint+new Point(2+n%5, 2+n/5);n++;
                Clear(farm,at);
                var c=new Crop(e.Seed,at.X,at.Y,farm);
                if(e.Ripe)c.growCompletely();
                if(e.Seed=="427"){c.programColored.Value=true;c.tintColor.Value=cropMatrix.Any(x=>x.Seed=="427")?Color.Blue:Color.Red;}
                if(e.Protect)c.modData["local.RiftIsolated/protected"]="1";
                var soil=new HoeDirt(1,c);soil.fertilizer.Value="368";farm.terrainFeatures[at.ToVector2()]=soil;
                Require(soil.readyForHarvest()==e.Ripe && ItemRegistry.Exists("(O)"+c.indexOfHarvest.Value),"fixture maturity and native produce "+e.Seed);
                cropMatrix.Add((at,e.Seed,c,e.Ripe,e.Protect));
            }
            p.CurrentToolIndex=0;p.Items[0]=ItemRegistry.Create(suite.Contains("Old")?key:regionKey);
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"actual starter right-click begins harvest");
            state=2;return;
        }
        if(Session!=null)return;
        var expected=new HashSet<string>();
        var failed=new List<string>();
        foreach(var e in cropMatrix)
        {
            var soil=(HoeDirt)farm.terrainFeatures[e.Tile.ToVector2()];
            bool harvested=e.Ripe&&!e.Protected;
            bool ok=soil.fertilizer.Value=="368" && soil.state.Value==1
                && (harvested?!soil.readyForHarvest():(ReferenceEquals(soil.crop,e.Crop)&&soil.readyForHarvest()==e.Ripe));
            if(harvested)
            {
                if(e.Crop.RegrowsAfterHarvest())ok&=ReferenceEquals(soil.crop,e.Crop);
                else ok&=soil.crop==null;
                expected.Add("(O)"+e.Crop.indexOfHarvest.Value);
            }
            Record("crop",$"{e.Seed} -> {e.Crop.indexOfHarvest.Value} regrows={e.Crop.RegrowsAfterHarvest()} readyAfter={soil.readyForHarvest()} protected={e.Protected} result={ok}");
            if(!ok)failed.Add(e.Seed);
        }
        if(suite=="bhCropBaseline")
        {
            Require(failed.Contains("BroccoliSeeds"),"installed build reproduces mature Broccoli not harvested");
            Record("other misses",string.Join(",",failed));
        }
        else
        {
            Require(failed.Count==0,"maturity, regrowth, water, fertilizer and protection: "+string.Join(",",failed));
            for(int n=0;n<4;n++){Call(Packs,"Claim");Call(Packs,"UnpackAll");}
            Record("backpack",string.Join(", ",p.Items.Where(i=>i!=null).Select(i=>$"{i.QualifiedItemId}×{i.Stack}")));
            Record("ground",string.Join(", ",farm.debris.Select(d=>d.item?.QualifiedItemId??d.itemId.Value).Where(i=>!string.IsNullOrEmpty(i))));
            foreach(var id in expected)Require(p.Items.CountId(id)>0,"real harvested item in backpack "+id);
            var flowers=p.Items.OfType<StardewValley.Objects.ColoredObject>().Where(i=>i.ItemId=="591").ToArray();
            Require(flowers.Any(i=>i.color.Value==Color.Red) && flowers.Any(i=>i.color.Value==Color.Blue),"both tulip colors remain distinct after packing");
        }
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }

    private double MeasureIntensityClick(IClickableMenu menu,string key,int next,bool choice)
    {
        var type=Feature("PainPointMenu");
        string label=(string)Call(type,"Text",key);
        var rows=((IEnumerable)Call(menu,"SettingLines")).Cast<object>().ToArray();
        int line=Array.FindIndex(rows,x=>{
            var first=AccessTools.Property(x.GetType(),"First").GetValue(x);
            return (string)AccessTools.Property(first.GetType(),"Title").GetValue(first)==label;
        });
        Require(line>=0,"effect intensity row is present");
        Call(menu,"MoveSettings",line-(int)Field(menu,"_settingsFirst"));
        var row=(Rectangle)Call(menu,"SettingsRow",line-(int)Field(menu,"_settingsFirst"));
        var hit=(Rectangle)Call(menu,"SettingControl",row);
        if(choice)menu.receiveLeftClick(hit.Center.X,hit.Center.Y,false);
        var drop=choice?(Rectangle)Field(menu,"_dropBounds"):hit;
        var sw=Stopwatch.StartNew();
        menu.receiveLeftClick(drop.Center.X,choice?drop.Top+2+next*32+15:drop.Center.Y,false);
        return sw.Elapsed.TotalMilliseconds;
    }

    private void EffectPreset()
    {
        if(!Context.IsPlayerFree)return;
        bool baseline=suite=="bhFxMenuBaseline";
        Set("BlackHoleShowEffects",true);Set("BlackHoleLowFX",false);
        var menu=AuditMenu("BlackHole");
        string cfgPath=System.IO.Path.Combine(root,"Mods","PainPoint","config.json");
        var before=System.IO.File.Exists(cfgPath)?System.IO.File.ReadAllText(cfgPath):null;
        var ms=new List<double>();
        for(int i=0;i<13;i++)
        {
            ms.Add(MeasureIntensityClick(menu,baseline?"bh.low":"bh.intensity",i%2==0?1:0,!baseline));
            Require((bool)Cfg("BlackHoleLowFX")== (i%2==0),"clicked preset "+i);
        }
        var sorted=ms.OrderBy(x=>x).ToArray();
        Record("menu switch",FormattableString.Invariant($"first={ms[0]:F2} ms median={sorted[6]:F2} ms max={sorted[^1]:F2} ms"));
        if(!baseline)
        {
            var during=System.IO.File.Exists(cfgPath)?System.IO.File.ReadAllText(cfgPath):null;
            Require(before==during,"switching does not write the config before closing");
        }
        menu.exitThisMenu(false);
        Require(System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(cfgPath)).RootElement.GetProperty("BlackHoleLowFX").GetBoolean(),"reduced preset persisted");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
