using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

public sealed partial class Probe
{
    private int saveWritingWorldFrames;
    private bool saveLockedOnWorldFrame;
    private bool checkpointBegan;
    private int menusWhileWriting;
    private bool autoMode;
    private void SaveCornerTest()
    {
        const string marker="local.FishCatchCount/CornerFixture";
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            autoMode=suite=="saveCornerAuto";
            Set("QuickSave",true);
            Set("AutoQuickSave",autoMode);
            Set("AutoSaveMinutes",5);
            Call(checkpoint,"SyncTimer");
            Game1.player.modData[marker]=autoMode?"quiet":"manual";
            Game1.timeOfDay=1440;
            Helper.Events.Display.RenderedWorld+=CornerWorldFrame;
            Helper.Events.Display.RenderedActiveMenu+=CornerMenuFrame;
            if(autoMode)
                AccessTools.Field(checkpoint,"nextSave").SetValue(null,DateTime.UtcNow.AddSeconds(-1));
            else Require((bool)Call(checkpoint,"Begin"),"manual checkpoint begins normally");
            state=2;return;
        }
        bool writing=AccessTools.Field(checkpoint,"writer").GetValue(null)!=null;
        if(writing)
        {
            checkpointBegan=true;
            Require(Game1.game1.IsSaving && !Context.IsPlayerFree,"native gameplay lock remains during the write");
            Require((bool)AccessTools.Field(checkpoint,"autoWriting").GetValue(null)==autoMode,"requested save source matches visual mode");
            state=3;return;
        }
        if(!checkpointBegan)return;
        Helper.Events.Display.RenderedWorld-=CornerWorldFrame;
        Helper.Events.Display.RenderedActiveMenu-=CornerMenuFrame;
        Require(!Game1.game1.IsSaving && !SaveGame.IsProcessing && Game1.activeClickableMenu==null,"normal inputs and menu state restored");
        string save=File.ReadAllText(SaveFile());
        Require(save.Contains(marker) && save.Contains("local.FishCatchCount/Checkpoint"),"native save actually persisted world data and checkpoint");
        if(autoMode)
        {
            Require(saveWritingWorldFrames>=1 && saveLockedOnWorldFrame,"world rendered while native write lock stayed active");
        }
        else Require(saveWritingWorldFrames==0,"manual save retains normal saving screen");
        Record("save",$"auto={autoMode} worldFrames={saveWritingWorldFrames} menuFrames={menusWhileWriting}");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
    private void CornerWorldFrame(object sender,RenderedWorldEventArgs e)
    {
        if(AccessTools.Field(checkpoint,"writer").GetValue(null)==null)return;
        saveWritingWorldFrames++;
        saveLockedOnWorldFrame|=Game1.game1.IsSaving && !Context.IsPlayerFree;
    }
    private void CornerMenuFrame(object sender,RenderedActiveMenuEventArgs e)
    {
        if(AccessTools.Field(checkpoint,"writer").GetValue(null)!=null)menusWhileWriting++;
    }
}
