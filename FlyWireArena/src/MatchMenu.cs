using System;
using System.Drawing;
using System.Windows.Forms;

namespace FlyWireArena {
internal sealed partial class Desk{
    Panel matchMenu;bool resumeAfterMenu;
    internal void Setup(){
        if(matchMenu!=null)return;
        resumeAfterMenu=!session.Paused;session.PauseAtBoundary();SetDrawer(0);
        var options=session.Latest.Config.Copy();
        var overlay=new Panel{Dock=DockStyle.Fill,BackColor=Ink.Dark,AutoScroll=true};matchMenu=overlay;Controls.Add(overlay);overlay.BringToFront();
        var page=new Panel{BackColor=Ink.Paper,Size=new Size(810,428)};overlay.Controls.Add(page);
        Action center=()=>page.Location=new Point(Math.Max(4,(overlay.ClientSize.Width-page.Width)/2),Math.Max(4,(overlay.ClientSize.Height-page.Height)/2));
        overlay.Resize+=(o,e)=>center();center();
        var title=new Label{Text="Choose a map",Font=Ink.Font(22,true),ForeColor=Ink.Text,AutoSize=true,Location=new Point(24,17)};page.Controls.Add(title);
        string missing;var supplied=CounterMap.Inspect(out missing);bool counter=PreferCounter||options.Mode==ArenaMode.Counterfly,lab=!PreferCounter&&options.Mode==ArenaMode.ScrollLab;PreferCounter=false;
        Button start=null,settings=null;
        var modes=new[]{MakeButton("Control Point",()=>{}),MakeButton("Bomb Defusal · 5v5",()=>{}),MakeButton("Scroll Lab",()=>{})};
        for(int j=0;j<3;j++){modes[j].SetBounds(268+j*179,17,174,36);page.Controls.Add(modes[j]);}
        var availability=new Label{Font=Ink.Font(18,true),ForeColor=Ink.Text,Location=new Point(26,105),Size=new Size(750,55),Visible=false};
        page.Controls.Add(availability);
        var cards=new Button[3];var previews=new Bitmap[3];var maps=new[]{ArenaMap.Trenches,ArenaMap.SmallCity,ArenaMap.Chamber};
        var desc=new Label{Font=Ink.Font(10),ForeColor=Ink.Muted,Location=new Point(25,280),Size=new Size(756,43)};
        page.Controls.Add(desc);
        var settingsPane=new Panel{Location=new Point(20,60),Size=new Size(770,284),BackColor=Ink.Paper,Visible=false};page.Controls.Add(settingsPane);
        var grid=new PropertyGrid{Dock=DockStyle.Right,Width=466,ToolbarVisible=false,HelpVisible=true,SelectedObject=options,ViewBackColor=Ink.Paper,ViewForeColor=Ink.Text,HelpBackColor=Ink.Panel,HelpForeColor=Ink.Text};settingsPane.Controls.Add(grid);
        var qualityLabel=new Label{Text="Scene quality",AutoSize=true,Location=new Point(6,7),Font=Ink.Font(10,true)};settingsPane.Controls.Add(qualityLabel);
        var quality=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(6,36),Width=278};
        quality.Items.AddRange(new object[]{"Native · smooth edges (up to 4×)","Native · single sample"});quality.SelectedIndex=Arena.EdgeSamples==4?0:1;
        settingsPane.Controls.Add(quality);
        var keep=new CheckBox{Text="Keep learned weights",Checked=true,AutoSize=true,Location=new Point(6,89)};
        var clear=new CheckBox{Text="Reset interventions",AutoSize=true,Location=new Point(6,120)};
        var fresh=new CheckBox{Text="Use new individuals",AutoSize=true,Location=new Point(6,151)};
        foreach(var c in new[]{keep,clear,fresh})settingsPane.Controls.Add(c);
        fresh.CheckedChanged+=(o,e)=>{keep.Enabled=clear.Enabled=!fresh.Checked;};
        Action exit=()=>{Controls.Remove(overlay);matchMenu=null;overlay.Dispose();foreach(var b in previews)if(b!=null)b.Dispose();Arena.Focus();RefreshChrome();};
        var back=MakeButton("Back to match",()=>{session.Paused=!resumeAfterMenu;exit();});back.SetBounds(23,361,159,43);page.Controls.Add(back);
        var transfer=MakeButton("Move current match",()=>{session.ChangeMap(options.Map);session.Paused=!resumeAfterMenu;exit();});transfer.SetBounds(6,223,244,39);settingsPane.Controls.Add(transfer);
        var prior=MakeButton("Restore prior pace",()=>{options.PriorPace();grid.Refresh();});prior.SetBounds(6,180,244,36);settingsPane.Controls.Add(prior);
        Action refresh=()=>{
            for(int j=0;j<3;j++)if(cards[j]!=null){bool selected=maps[j]==options.Map;
                cards[j].FlatAppearance.BorderSize=selected?3:1;cards[j].FlatAppearance.BorderColor=selected?Ink.Green:Ink.Edge;
                cards[j].BackColor=selected?Ink.Panel:Ink.Dark;cards[j].Text=MapCard.Name(maps[j])+(selected?"   ✓":"");}
            desc.Text=MapCard.Description(options.Map);
            transfer.Enabled=options.Mode==ArenaMode.CityControlPoint&&session.Latest.Config.Mode==ArenaMode.CityControlPoint&&options.Map!=session.Latest.Config.Map;
            if(start!=null){
                for(int j=0;j<3;j++){bool on=j==(lab?2:counter?1:0);modes[j].BackColor=on?Ink.Green:Ink.Dark;modes[j].ForeColor=on?Ink.Dark:Ink.Text;}
                title.Text=settingsPane.Visible?"Match settings":lab?"Scroll Lab":counter?"Bomb Defusal":"Choose a map";
                start.Text=lab?"Open the lab":counter&&supplied==null?"Unavailable":"Start match";
                foreach(var card in cards)card.Visible=!counter&&!lab&&!settingsPane.Visible;
                availability.Visible=(counter||lab)&&!settingsPane.Visible;
                availability.Text=supplied==null?"Map not available":supplied.Name;
                start.Enabled=!counter||supplied!=null;settings.Enabled=start.Enabled&&!lab;
                if(lab){availability.Text="Scroll Lab";desc.Text=MapCard.Description(ArenaMap.ScrollRoom)+"   Teal: Locked-in, Doomscroll, Brainrot, One-more, Lurker Fly. Amber: Tryhard, Dopamine, Sigma, Five-min, Comment Fly.";
                    options.Mode=ArenaMode.ScrollLab;options.Map=ArenaMap.ScrollRoom;options.RoundMap=null;options.Flies=10;}
                if(counter){desc.Text=supplied==null?missing+"   ·   Requires spawn groups, buy regions, sites A/B and a geometry adapter.":"Five flies per team · autonomous shop · round objective";
                    if(supplied!=null){options.Mode=ArenaMode.Counterfly;options.Map=supplied.Arena;options.RoundMap=supplied;options.Flies=10;}}
            }
            grid.Refresh();};
        for(int j=0;j<maps.Length;j++){var map=maps[j];var card=MakeButton(MapCard.Name(map),()=>{
                options.Map=map;if(map==ArenaMap.Chamber){if(options.Mode==ArenaMode.CityControlPoint)options.Mode=ArenaMode.Competition;}
                else{options.Mode=ArenaMode.CityControlPoint;options.Flies=12;}refresh();});
            previews[j]=MapCard.Preview(map);card.Image=previews[j];card.TextImageRelation=TextImageRelation.ImageAboveText;
            card.Font=Ink.Font(12,true);card.TextAlign=ContentAlignment.MiddleCenter;card.SetBounds(24+j*256,75,249,188);cards[j]=card;page.Controls.Add(card);}
        grid.PropertyValueChanged+=(o,e)=>{if(counter||lab){refresh();return;}if(options.Map==ArenaMap.Trenches){options.Mode=ArenaMode.CityControlPoint;options.Flies=12;}
            else if(options.Mode==ArenaMode.CityControlPoint){options.Flies=12;if(options.Map==ArenaMap.Chamber)options.Map=ArenaMap.SmallCity;}refresh();};
        settings=MakeButton("Settings",()=>{bool show=!settingsPane.Visible;settingsPane.Visible=show;
            foreach(var c in cards)c.Visible=!show;desc.Visible=!show;title.Text=show?"Match settings":"Choose a map";
            settings.Text=show?"Back to maps":"Settings";foreach(var m in modes)m.Enabled=!show;availability.Visible=(counter||lab)&&!show;if(show)settingsPane.BringToFront();else refresh();});
        settings.SetBounds(455,361,143,43);page.Controls.Add(settings);
        start=MakeButton("Start match",()=>{options.Check();session.Reset(options,keep.Checked,clear.Checked,fresh.Checked);Arena.EdgeSamples=quality.SelectedIndex==0?4:0;
            inspect.Clear();SelectFly(lab?1:0);if(counter||lab)Arena.Recenter();else Arena.Home();session.Paused=false;exit();});
        Ink.Primary(start);start.SetBounds(609,361,174,43);page.Controls.Add(start);
        modes[0].Click+=(o,e)=>{counter=false;if(lab){lab=false;options.Mode=ArenaMode.CityControlPoint;options.Flies=12;options.Map=ArenaMap.Trenches;}if(options.Mode==ArenaMode.Counterfly){options.RoundMap=null;options.Mode=ArenaMode.CityControlPoint;options.Flies=12;options.Map=ArenaMap.Trenches;}refresh();};
        modes[1].Click+=(o,e)=>{counter=true;lab=false;refresh();};
        modes[2].Click+=(o,e)=>{counter=false;lab=true;refresh();};
        refresh();start.Focus();
    }
}
}
