using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using Obj=StardewValley.Object;

namespace FishCatchCount;

public partial class ModConfig
{
    public bool BlackHoleLiveFX {get;set;}=true;
    public bool BlackHoleAudio {get;set;}=true;
    public int BlackHoleAudioVolume {get;set;}=100;
    public bool BlackHoleCustomAudio {get;set;}
    public bool BlackHoleAll {get;set;}
    public bool BlackHolePack {get;set;}=true;
    public int BlackHoleShake {get;set;}=55;
}

// Each parcel contains inventory data; opening it never rolls a loot table.
internal sealed partial class SingularityPacks
{
    internal const string Id="local.FishCatchCount_Parcel";
    internal const string Key="(O)"+Id;
    private const string Image="Mods/local.FishCatchCount/Parcel";
    private const string Contents="local.FishCatchCount/Contents";
    private const string Reserve="local.FishCatchCount/ParcelQueue";
    internal readonly record struct Kind(string Id,int Quality,int Price,int? Preserve,string Parent,uint? Color=null,bool SameColorIndex=false);
    internal readonly record struct Entry(Kind Kind,int Count);
    private readonly Dictionary<Kind,int> totals=new();
    private readonly Farmer owner=Game1.player;
    internal static bool IsPack(Item item)=>item?.QualifiedItemId==Key;
    internal static void Register(IModHelper h,Harmony harmony)
    {
        RegisterGround(h,harmony);
        RegisterInventory(harmony);
        harmony.Patch(AccessTools.Method(typeof(StardewValley.Menus.ItemGrabMenu),nameof(StardewValley.Menus.ItemGrabMenu.receiveRightClick)),prefix:new HarmonyMethod(typeof(SingularityPacks),nameof(ChestRightClick)));
        h.Events.Content.AssetRequested+=(_,e)=>
        {
            if(e.NameWithoutLocale.IsEquivalentTo(Image))
                e.LoadFrom(Icon,AssetLoadPriority.Exclusive);
            if(e.NameWithoutLocale.IsEquivalentTo("Data/Objects"))
                e.Edit(data=>data.AsDictionary<string,ObjectData>().Data[Id]=new ObjectData
                {
                    Name=Id,DisplayName=Singularity.T("pack"),Description=Singularity.T("packdesc"),
                    Type="Basic",Category=-8,Price=0,Texture=Image,SpriteIndex=0,Edibility=-300,
                    ContextTags=new(){"not_placeable"},CanBeGivenAsGift=false,CanBeTrashed=false,ExcludeFromShippingCollection=true,ExcludeFromRandomSale=true
                });
        };
        harmony.Patch(AccessTools.Method(typeof(Obj),nameof(Obj.maximumStackSize)),postfix:new HarmonyMethod(typeof(SingularityPacks),nameof(StackSize)));
        harmony.Patch(AccessTools.Method(typeof(Obj),nameof(Obj.getDescription)),postfix:new HarmonyMethod(typeof(SingularityPacks),nameof(Describe)));
    }

    private static Texture2D Icon()
    {
        string[] art={
            "       ww       ","    bbcwwcbb    ","  bbwwccaaawbb  "," bccbbaaaabbbwb ",
            " bdddwbbbbwyyab "," bbbbdwwwwbbbb  "," bcccbkaakbcccb "," bdccbkwwkbcddb ",
            " bdddbkaakbdddb "," bdddcbbbbcdddb "," bdbbdcwwcdbbdb "," bbdcbdaadbcdbb ",
            "  bdddbwwbdddb  ","    bbdaacbb    ","      bbbb      ","                "};
        var pixels=art.SelectMany(s=>s.PadRight(16).Take(16)).Select(c=>c switch{
            'b'=>new Color(47,27,66),'c'=>new Color(116,194,217),'w'=>new Color(255,248,198),
            'd'=>new Color(82,73,146),'k'=>new Color(26,18,40),'y'=>new Color(190,87,46),'a'=>new Color(255,185,58),_=>Color.Transparent}).ToArray();
        var texture=new Texture2D(Game1.graphics.GraphicsDevice,16,16);
        texture.SetData(pixels);
        return texture;
    }
    private static void StackSize(Obj __instance,ref int __result)
    {
        if(IsPack(__instance)) __result=1;
    }
    private static Entry[] Read(Item pack)
    {
        if(!IsPack(pack) || pack.Stack!=1 || !pack.modData.TryGetValue(Contents,out string raw)) return null;
        var entries=JsonConvert.DeserializeObject<Entry[]>(raw);
        return entries is {Length:>=1 and <=4} && entries.All(x=>!string.IsNullOrEmpty(x.Kind.Id) && x.Count is >=1 and <=999
            && x.Kind.Id!=Key && x.Kind.Id!=SingularityCore.Key && ItemRegistry.Exists(x.Kind.Id))?entries:null;
    }
    private static void Describe(Obj __instance,ref string __result)
    {
        if(!IsPack(__instance)) return;
        try
        {
            var lines=Read(__instance);
            if(lines!=null) __result+="\n"+string.Join("\n",lines.Select(e=>$"{Restore(e.Kind).DisplayName} ×{e.Count}"));
        }
        catch { /* Keep a damaged parcel sealed. */ }
    }
    internal static Entry Prepare(Debris debris,Obj item)
    {
        var kind=new Kind(item.QualifiedItemId,debris.item==null?debris.itemQuality:item.Quality,
            item.Price,(int?)item.preserve.Value,item.preservedParentSheetIndex.Value,
            (item as StardewValley.Objects.ColoredObject)?.color.Value.PackedValue,
            item is StardewValley.Objects.ColoredObject colored && colored.colorSameIndexAsParentSheetIndex.Value);
        int qty=debris.item==null?debris.Chunks.Count:item.Stack;
        if(qty<=0)throw new InvalidOperationException("Empty parcel entry");
        return new Entry(kind,qty);
    }

    internal static Entry PrepareForage(Obj item,int count) => new(
        new Kind(item.QualifiedItemId,item.Quality,item.Price,(int?)item.preserve.Value,item.preservedParentSheetIndex.Value),count);

    // Commit only after the map successfully removed the source. No per-drop closures.
    internal void Record(Entry entry) => totals[entry.Kind]=totals.GetValueOrDefault(entry.Kind)+entry.Count;
    private string checkedReserve;
    private bool hasReserveCheck,reserveValid;
    internal bool CanStoreOwner()
    {
        if(!owner.modData.TryGetValue(Reserve,out var raw))return true;
        if(!hasReserveCheck || checkedReserve!=raw){
            checkedReserve=raw;hasReserveCheck=true;reserveValid=CanStore(owner);
        }
        return reserveValid;
    }

    private static Obj Restore(Kind kind)
    {
        Obj item=kind.Color.HasValue
            ?new StardewValley.Objects.ColoredObject(ItemRegistry.GetDataOrErrorItem(kind.Id).ItemId,1,new Color(kind.Color.Value))
            :ItemRegistry.Create<Obj>(kind.Id,1,kind.Quality);
        item.Quality=kind.Quality;
        if(item is StardewValley.Objects.ColoredObject colored)colored.colorSameIndexAsParentSheetIndex.Value=kind.SameColorIndex;
        item.Price=kind.Price;
        item.preserve.Value=(Obj.PreserveType?)kind.Preserve;
        item.preservedParentSheetIndex.Value=kind.Parent;
        return item;
    }

    private static List<string> Waiting(Farmer p)=>p.modData.TryGetValue(Reserve,out string raw)
        ?JsonConvert.DeserializeObject<List<string>>(raw)??new():new();
    internal static bool HasPending=>SessionAccess.Solo && Game1.player.modData.ContainsKey(Reserve);

    internal static bool CanStore(Farmer player)
    {
        if(!player.modData.TryGetValue(Reserve,out var raw))return true;
        try
        {
            var queue=JsonConvert.DeserializeObject<List<string>>(raw);
            return queue!=null && queue.All(s=>!string.IsNullOrWhiteSpace(s));
        }
        catch(JsonException){return false;}
    }
    private static void Store(Farmer p,List<string> queue)
    {
        if(queue.Count==0)p.modData.Remove(Reserve);
        else p.modData[Reserve]=JsonConvert.SerializeObject(queue);
    }
    private readonly List<string> draft=new();
    private IEnumerator<string> drafting;
    private bool draftReady;
    private IEnumerable<string> DraftGroups()
    {
        var group=new List<Entry>(4);
        foreach(var pair in totals)
        {
            int limit=Math.Clamp(Restore(pair.Key).maximumStackSize(),1,999);
            for(int n=pair.Value;n>0;n-=limit){
                if(group.Count==4 || group.Any(x=>x.Kind.Id==pair.Key.Id)){
                    yield return JsonConvert.SerializeObject(group);group.Clear();
                }
                group.Add(new Entry(pair.Key,Math.Min(n,limit)));
                yield return null;
            }
        }
        if(group.Count!=0)yield return JsonConvert.SerializeObject(group);
    }
    internal bool PrepareSlice(System.Diagnostics.Stopwatch budget,double deadline)
    {
        if(draftReady || totals.Count==0)return true;
        drafting??=DraftGroups().GetEnumerator();
        int n=0;
        while(budget==null || n++<12 && budget.Elapsed.TotalMilliseconds<deadline)
        {
            if(!drafting.MoveNext()){
                drafting.Dispose();drafting=null;draftReady=true;return true;
            }
            if(drafting.Current is string ready)draft.Add(ready);
        }
        return false;
    }
    private readonly GameLocation startMap=Game1.currentLocation;
    internal void Finish()
    {
        if(totals.Count==0)return;
        // Interruptions finish the same draft synchronously. Nothing is credited
        // until the full draft is appended to the current, authoritative reserve.
        PrepareSlice(null,double.PositiveInfinity);
        var queue=Waiting(owner);
        queue.AddRange(draft);
        int made=draft.Count;
        Store(owner,queue);
        draft.Clear();
        totals.Clear();
        // On transition to co-op, keep the sealed balance on the original owner.
        int previous=queue.Count-made;
        int left=Safe && ReferenceEquals(owner,Game1.player)?Deliver(owner,queue):queue.Count;
        // Only spill NEW parcels. Older reserves have no relation to this location.
        int ground=0;
        if(left>previous && Safe && owner==Game1.player && startMap==Game1.currentLocation && ModEntry.Config.BlackHoleGround && Context.IsPlayerFree)
            ground=Spill(owner,queue,left-previous);
        if(Context.IsWorldReady)Singularity.Notify("packed",new{n=made,ground,left=queue.Count});
    }

    private static int Deliver(Farmer p,List<string> queue)
    {
        for(int slot=0;slot<Math.Min(p.MaxItems,p.Items.Count) && queue.Count>0;slot++)
        {
            if(p.Items[slot]!=null)continue;
            var parcel=Sealed(queue[^1]);
            p.Items[slot]=parcel;
            queue.RemoveAt(queue.Count-1);
        }
        Store(p,queue);
        return queue.Count;
    }
    internal static void Claim()
    {
        if(!Safe)return;
        if(!CanStore(Game1.player)){Singularity.Reject("damaged");return;}
        var p=Game1.player;
        var queue=Waiting(p);
        int before=queue.Count,left=Deliver(p,queue);
        Singularity.Notify("claimed",new{n=before-left,left});
    }

    private static Obj Sealed(string raw)
    {
        var parcel=ItemRegistry.Create<Obj>(Key);
        parcel.modData[Contents]=raw;
        return parcel;
    }

    internal static bool Open()
    {
        var p=Game1.player;
        if(!IsPack(p.CurrentItem))return false;
        if(!Safe || !Context.IsPlayerFree)return Singularity.Reject("busy");
        var result=Transfer(p,p.CurrentItem,p.CurrentToolIndex);
        if(result.Error!=null)return ReportTransfer(result);
        Game1.playSound("coin");
        Singularity.Notify("opened");
        return true;
    }

    private readonly record struct TransferResult(string Error,int Missing=0);
    private static bool ReportTransfer(TransferResult result)
    {
        if(result.Error=="nospace")
        {
            Singularity.Notify("nospace",new{n=result.Missing});
            return false;
        }
        return Singularity.Reject(result.Error);
    }

    // Virtual extra slots make the shortage exact without modifying any existing stacks.
    // A held parcel frees its own slot; ground/reserve parcels do not.
    private static TransferResult PlanTransfer(Farmer p,Item parcel,int index,
        out List<Item> slots,out List<int> counts)
    {
        return PlanSlots(p.Items,Math.Min(p.MaxItems,p.Items.Count),parcel,index,out slots,out counts);
    }

    private static TransferResult PlanSlots(IList<Item> inventory,int capacity,Item parcel,int index,
        out List<Item> slots,out List<int> counts)
    {
        slots=inventory.Take(capacity).ToList();
        while(slots.Count<capacity)slots.Add(null);
        counts=slots.Select(i=>i?.Stack??0).ToList();
        if(index>=0)
        {
            if(index>=capacity || !ReferenceEquals(slots[index],parcel))return new("busy");
            slots[index]=null;counts[index]=0;
        }
        try
        {
            var entries=Read(parcel);
            if(entries==null)return new("damaged");
            foreach(var entry in entries)
            {
                var item=Restore(entry.Kind);
                int left=entry.Count;
                for(int i=0;i<slots.Count && left>0;i++)
                {
                    if(slots[i]==null || slots[i].Quality!=item.Quality || !slots[i].canStackWith(item))continue;
                    int amount=Math.Min(left,Math.Max(0,slots[i].maximumStackSize()-counts[i]));
                    counts[i]+=amount;
                    left-=amount;
                }
                int max=item.maximumStackSize();
                if(max<1)return new("damaged");
                while(left>0)
                {
                    int slot=slots.IndexOf(null), placed=Math.Min(left,max);
                    if(slot<0){slots.Add(item);counts.Add(placed);}
                    else {slots[slot]=item;counts[slot]=placed;}
                    left-=placed;
                    if(left>0)item=Restore(entry.Kind);
                }
            }
        }
        catch(Exception ex)
        {
            ModEntry.Instance.Monitor.Log($"Parcel validation failed: {ex.Message}",LogLevel.Warn);
            return new("damaged");
        }
        int missing=slots.Count-capacity;
        return missing>0?new TransferResult("nospace",missing):default;
    }

    private static TransferResult Transfer(Farmer p,Item parcel,int index=-1,Func<bool> detach=null)
    {
        var result=PlanTransfer(p,parcel,index,out var slots,out var counts);
        if(result.Error!=null)return result;
        if(index>=0 && !ReferenceEquals(p.Items[index],parcel) || detach!=null && !detach())return new("busy");
        for(int i=0;i<slots.Count;i++)
        {
            if(slots[i]!=null && slots[i].Stack!=counts[i])slots[i].Stack=counts[i];
            if(!ReferenceEquals(p.Items[i],slots[i]))p.Items[i]=slots[i];
        }
        return default;
    }

    internal static void UnpackAll()
    {
        if(!Safe || Game1.player.UsingTool){Singularity.Reject("busy");return;}
        var p=Game1.player;
        int opened=0,bad=0,remaining=0;
        var blocked=new List<(Item Item,int Slot)>();
        void Count(Item item,int slot,TransferResult result)
        {
            if(result.Error==null)opened++;
            else
            {
                remaining++;
                if(result.Error=="damaged")bad++;
                if(result.Error=="nospace")blocked.Add((item,slot));
            }
        }
        for(int i=0;i<Math.Min(p.MaxItems,p.Items.Count);i++)
            if(IsPack(p.Items[i]))
            {
                var parcel=p.Items[i];
                Count(parcel,i,Transfer(p,parcel,i));
            }
        bool intact=CanStore(p);
        if(intact)
        {
            var queue=Waiting(p);
            for(int i=queue.Count-1;i>=0;i--)
            {
                var parcel=Sealed(queue[i]);
                var result=Transfer(p,parcel);
                if(result.Error==null)queue.RemoveAt(i);
                Count(parcel,-1,result);
            }
            Store(p,queue);
        }
        else bad++;
        foreach(var (tile,obj) in Nearby(p))
            Count(obj,-1,Transfer(p,obj,-1,()=>Remove(p.currentLocation,tile,obj)));
        if(opened>0)Game1.playSound("coin");
        if(intact)Singularity.Notify("bulk-result",new{n=opened,left=remaining});
        int min=int.MaxValue;
        foreach(var (item,slot) in blocked)
        {
            var next=PlanTransfer(p,item,slot,out _,out _);
            if(next.Error=="nospace")min=Math.Min(min,next.Missing);
        }
        if(min<int.MaxValue)Singularity.Notify("bulk-space",new{n=min});
        if(bad>0)Singularity.Reject("damaged");
    }
}
