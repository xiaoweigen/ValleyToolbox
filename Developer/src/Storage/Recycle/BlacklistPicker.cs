using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace FishCatchCount;

internal sealed partial class PainPointMenu
{
    private sealed record Entry(ParsedItemData Data, string Group, string SearchKey)
    {
        public string Id => Data.QualifiedItemId;
    }
    private Entry[] _allItems, _picking;
    private readonly HashSet<string> _chosen = new(StringComparer.Ordinal);
    private readonly HashSet<string> _bagTypes = new(StringComparer.Ordinal);
    private string _pickQuery = "", _pickGroup = "all";
    private string[] _categories;
    private bool _pickDropdown;
    private int _pickTop, _groupTop;
    private int PickColumns => _settingsBody.Width >= 640 ? 2 : 1;
    private int PickRows => Math.Max(1, (_settingsBody.Height - 108) / 60);
    private int GroupRows => Math.Max(1, (_settingsBody.Height - 108) / 39);
    private int LastPickRow => Math.Max(0, (_picking.Length + PickColumns - 1) / PickColumns - PickRows);
    private Rectangle ApplyPick => new(_settingsBody.Right - 150, _settingsBody.Y, 146, 38);
    private Rectangle CancelPick => new(ApplyPick.Left - 104, _settingsBody.Y, 96, 38);
    private Rectangle PickGroup => new(_settingsBody.X, _settingsBody.Y+48, Math.Min(196,_settingsBody.Width/3),40);
    private Rectangle PickClear => new(_settingsBody.Right-48, PickGroup.Y,44,40);
    private Rectangle PickSearch => new(PickGroup.Right+6,PickGroup.Y,PickClear.Left-PickGroup.Right-12,40);
    private Rectangle GroupCell(int n) => new(_settingsBody.X+n%2*(_settingsBody.Width/2),_settingsBody.Y+97+n/2*39,_settingsBody.Width/2-6,36);
    private Rectangle PickCell(int n)
    {
        int w = _settingsBody.Width / PickColumns;
        return new Rectangle(_settingsBody.X + n % PickColumns * w, _settingsBody.Y + 99 + n / PickColumns * 60, w - 5, 56);
    }

    private static string ClassifyItem(ParsedItemData data) => data.GetItemTypeId() switch
    {
        "(W)" => "weapons", "(T)" => "tools", "(BC)" => "machines",
        "(F)" or "(WP)" or "(FL)" or "(M)" => "furniture",
        "(H)" or "(S)" or "(P)" or "(B)" or "(TR)" => "wear",
        "(O)" => data.Category switch
        {
            -4 or -21 or -22 => "fish", -2 or -12 or -15 => "minerals",
            -75 or -79 or -80 or -81 or -17 => "produce", -74 or -19 => "seeds",
            -5 or -6 or -14 or -18 => "animal", -7 or -26 => "food",
            -8 or -16 => "materials", -95 or -96 or -97 or -98 or -99 => "wear",
            _ => data.ObjectType=="Arch" ? "artifacts" : "other"
        },
        _ => "other"
    };

    private void BeginPicker()
    {
        CancelPicker();
        if (!SessionAccess.Solo) { InventoryAid.Run("solo"); return; }
        // Resolve metadata once per menu. Never instantiate thousands of tools or load every texture.
        if (_allItems == null)
        {
            var entries = new Dictionary<string,Entry>(StringComparer.Ordinal);
            foreach (var type in ItemRegistry.ItemTypes)
            {
                try
                {
                    foreach (var rawId in type.GetAllIds())
                    {
                        var data = ItemRegistry.GetData(type.Identifier+rawId);
                        if (data == null || data.IsErrorItem) continue;
                        entries.TryAdd(data.QualifiedItemId,new Entry(data,ClassifyItem(data),
                            $"{data.DisplayName} {data.InternalName} {data.QualifiedItemId}"));
                    }
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.Monitor.LogOnce($"Item catalog {type.Identifier}: {ex.Message}",StardewModdingAPI.LogLevel.Warn);
                }
            }
            // Lead with regular inventory objects, leaving decorative and secret items searchable.
            _allItems=entries.Values.OrderBy(e=>e.Data.GetItemTypeId()!="(O)")
                .ThenBy(e=>int.TryParse(e.Data.ItemId,out int id)?id:int.MaxValue)
                .ThenBy(e=>e.Data.DisplayName,StringComparer.CurrentCulture).ThenBy(e=>e.Id).ToArray();
            _categories=new[]{"all","bag","selected","produce","seeds","fish","animal","food","minerals","materials",
                "artifacts","machines","furniture","wear","tools","weapons","other"};
        }
        _chosen.UnionWith(InventoryAid.Blacklist);
        foreach(var item in Game1.player.Items) if(item!=null)_bagTypes.Add(item.QualifiedItemId);
        FilterPicker();
    }

    private void FilterPicker()
    {
        string[] parts=_pickQuery.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        _picking=_allItems.Where(e=>(_pickGroup switch
        {
            "all"=>true, "bag"=>_bagTypes.Contains(e.Id), "selected"=>_chosen.Contains(e.Id), _=>e.Group==_pickGroup
        }) && parts.All(s=>e.SearchKey.Contains(s,StringComparison.CurrentCultureIgnoreCase))).ToArray();
        _pickTop=0;
    }

    private void CancelPicker()
    {
        _chosen.Clear(); _bagTypes.Clear(); _picking=null;
        _pickTop=_groupTop=0; _pickDropdown=false; _pickQuery=""; _pickGroup="all";
    }

    private void ScrollPicker(int delta)
    {
        if (_pickDropdown) _groupTop=Math.Clamp(_groupTop+delta,0,Math.Max(0,(_categories.Length+1)/2-GroupRows));
        else _pickTop=Math.Clamp(_pickTop+delta,0,LastPickRow);
    }

    private void DrawPicker(SpriteBatch b)
    {
        ScrollPicker(0);
        int x=_settingsBody.X;
        LabelLeft(b,new Rectangle(x,ApplyPick.Y,Math.Max(1,CancelPick.Left-x-4),40),
            Text("bin.count")+" "+_chosen.Count+"   ·   "+Text("bin.matches")+" "+_picking.Length,Game1.textColor,4);
        DrawButton(b,CancelPick,Text("bin.cancel"));
        DrawButton(b,ApplyPick,Text("bin.apply"));
        DrawButton(b,PickGroup,Text("group."+_pickGroup)+"  v");
        DrawButton(b,PickSearch,Editing && _kind==InputKind.Picker ? _pickQuery+"|" : _pickQuery.Length==0 ? Text("bin.search") : _pickQuery);
        DrawButton(b,PickClear,"×");
        if (_pickDropdown)
        {
            for(int n=0; n<2*GroupRows && _groupTop*2+n<_categories.Length; n++)
                DrawButton(b,GroupCell(n),Text("group."+_categories[_groupTop*2+n]));
        }
        else
        {
            if (_picking.Length==0) LabelLeft(b,PickCell(0),Text("bin.empty"),Game1.textColor,6);
            for(int n=0;n<PickRows*PickColumns && _pickTop*PickColumns+n<_picking.Length;n++)
            {
                var entry=_picking[_pickTop*PickColumns+n];
                var cell=PickCell(n);
                bool on=_chosen.Contains(entry.Id);
                DrawSettingCard(b,cell,on);
                var data=entry.Data;
                var source=data.GetSourceRect();
                float scale=40f/Math.Max(1,Math.Max(source.Width,source.Height));
                b.Draw(data.GetTexture(),new Vector2(cell.X+32,cell.Center.Y),source,Color.White,0f,
                    new Vector2(source.Width,source.Height)/2f,scale,SpriteEffects.None,0f);
                LabelLeft(b,new Rectangle(cell.X+58,cell.Y,cell.Width-110,cell.Height),data.DisplayName,Game1.textColor,3);
                DrawCheck(b,new Rectangle(cell.Right-46,cell.Center.Y-15,30,30),on,"",0,null);
            }
        }
        int top=_pickDropdown?_groupTop:_pickTop;
        int last=_pickDropdown?Math.Max(0,(_categories.Length+1)/2-GroupRows):LastPickRow;
        if (last>0)
        {
            DrawButton(b,_settingsPrevious,"<",top>0);
            DrawButton(b,_settingsNext,">",top<last);
            LabelLeft(b,new Rectangle(x,_settingsBody.Bottom+5,_settingsBody.Width-100,32),
                _pickDropdown ? $"{top+1} / {last+1}" :
                    $"{top*PickColumns+1} – {Math.Min(_picking.Length,(top+PickRows)*PickColumns)} / {_picking.Length}",Game1.textColor,4);
        }
    }

    private void ClickPicker(int x,int y)
    {
        if (CancelPick.Contains(x,y)) { CancelPicker(); return; }
        if (ApplyPick.Contains(x,y))
        {
            InventoryAid.ConfirmChoices(_chosen);
            CancelPicker(); _settingsFirst=0;
            Game1.playSound("coin"); return;
        }
        if(PickSearch.Contains(x,y)){_pickDropdown=false;BeginText(InputKind.Picker,_pickQuery);return;}
        if(PickClear.Contains(x,y)){_pickDropdown=false;_pickQuery="";FilterPicker();return;}
        if(PickGroup.Contains(x,y)){_pickDropdown=!_pickDropdown;_groupTop=0;return;}
        if(_settingsPrevious.Contains(x,y)){ScrollPicker(_pickDropdown ? -GroupRows : -PickRows);return;}
        if(_settingsNext.Contains(x,y)){ScrollPicker(_pickDropdown ? GroupRows : PickRows);return;}
        if(_pickDropdown)
        {
            for(int n=0;n<2*GroupRows && _groupTop*2+n<_categories.Length;n++)
                if(GroupCell(n).Contains(x,y))
                {
                    _pickGroup=_categories[_groupTop*2+n];_pickDropdown=false;FilterPicker();return;
                }
            return;
        }
        for(int n=0;n<PickRows*PickColumns && _pickTop*PickColumns+n<_picking.Length;n++)
        {
            if (!PickCell(n).Contains(x,y)) continue;
            string id=_picking[_pickTop*PickColumns+n].Id;
            if (!_chosen.Add(id)) _chosen.Remove(id);
            Game1.playSound("smallSelect");
            return;
        }
    }
}
