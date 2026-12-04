using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FlyWireArena {
internal sealed class Inspector : Control {
    readonly Font title=Ink.Font(15,true),section=Ink.Font(9,true),normal=Ink.Font(9),mono=new Font("Consolas",9);
    public int Selected;int lastFrame=-1,lastId=-1;
    readonly Queue<double[]> history=new Queue<double[]>();readonly Session session;
    public Inspector(Session s){session=s;Dock=DockStyle.Fill;BackColor=Ink.Paper;DoubleBuffered=true;}
    public void Clear(){history.Clear();lastFrame=-1;}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;var s=session.Latest;int i=Math.Min(Selected,s.Bodies.Length-1);var b=s.Bodies[i];
        if(i!=lastId||s.Frame<lastFrame){Clear();lastId=i;}
        if(history.Count==0 || lastFrame!=s.Frame){history.Enqueue(new[]{s.Readout[i][0],s.Readout[i][4],s.Readout[i][5],(double)s.Spikes[i]});while(history.Count>96)history.Dequeue();lastFrame=s.Frame;}
        int x=16,y=4,wide=Width-34;Color accent=Ink.Accent[i%12];
        Action<string,int> sub=(t,h)=>Ink.Label(g,t,section,Ink.Muted,x,h);
        Action<string,string,int> row=(t,v,h)=>{Ink.Label(g,t,normal,Ink.Muted,x,h);Ink.Label(g,v,mono,Ink.Text,x+wide*.54f,h);};
        Ink.Label(g,b.Out&&s.Config.Mode==ArenaMode.CityControlPoint?(b.Action=="Spawn blocked"?b.Action:"Respawn "+(Math.Max(0,b.ReturnFrame-s.Frame)*World.Dt).ToString("0.0")+" s"):b.Action,title,accent,x,y);y+=35;
        row("Body condition",(100-b.Damage).ToString("0.0")+" / 100",y);y+=20;
        row("Energy",b.Energy.ToString("0.0")+" / 100",y);y+=20;
        row("Fatigue",b.Fatigue.ToString("0.00"),y);y+=29;
        sub("Modeled signals",y);y+=23;
        Action<string,double,Color> bar=(name,v,col)=>{
            Ink.Label(g,name,normal,Ink.Text,x,y);Ink.Label(g,v.ToString("0.00"),mono,col,x+wide-39,y);
            using(var bg=new SolidBrush(Ink.C("47534A")))g.FillRectangle(bg,x,y+18,wide,4);
            using(var fg=new SolidBrush(col))g.FillRectangle(fg,x,y+18,(float)(wide*World.Clamp(v)),4);y+=29;
        };
        bar("Nociceptive input",b.Noci,Ink.C("F2A585"));bar("Appetitive trace",b.Positive,Ink.Green);bar("Aversive trace",b.Negative,Ink.C("DDA9C5"));
        y+=5;sub("Neural readouts",y);y+=22;
        int chartY=y,chartH=51;using(var bg=new SolidBrush(Ink.C("38443E")))g.FillRectangle(bg,x,y,wide,chartH);
        var hst=history.ToArray();Color[] colors={Ink.Green,Ink.C("AA733E"),Ink.C("DDA9C5")};
        for(int k=0;k<3;k++)for(int p=1;p<hst.Length;p++)Ink.Line(g,colors[k],1.6f,new PointF(x+(p-1)*wide/95f,(float)(chartY+chartH-hst[p-1][k]*chartH)),new PointF(x+p*wide/95f,(float)(chartY+chartH-hst[p][k]*chartH)));
        y+=chartH+3;Ink.Label(g,"Odor L",normal,colors[0],x,y);Ink.Label(g,"Touch",normal,colors[1],x+62,y);Ink.Label(g,"Noci",normal,colors[2],x+119,y);y+=24;
        row("Spikes / 20 ms",s.Spikes[i].ToString("N0"),y);y+=20;
        double spikeMax=Math.Max(1,hst.Max(p=>p[3]));int spikeHeight=23;
        using(var bg=new SolidBrush(Ink.C("38443E")))g.FillRectangle(bg,x,y,wide,spikeHeight);
        for(int p=1;p<hst.Length;p++)Ink.Line(g,Ink.C("516B75"),1.3f,new PointF(x+(p-1)*wide/95f,(float)(y+spikeHeight-hst[p-1][3]/spikeMax*spikeHeight)),new PointF(x+p*wide/95f,(float)(y+spikeHeight-hst[p][3]/spikeMax*spikeHeight)));
        y+=spikeHeight+5;
        row("Learned |w| max",s.Weights[i].Max(v=>Math.Abs(v)).ToString("0.000"),y);y+=24;
        row("Hits given / taken",b.Hits+" / "+b.Received,y);y+=22;
        Ink.Label(g,"Latest: "+b.Recent,normal,Ink.Muted,x,y);y+=32;
        sub("Equipment and flight",y);y+=23;
        if(s.Round!=null){
            var f=s.Round.Flies[i];row("Task reward",f.Reward.ToString("0.00"),y);y+=21;
            row("Moving accuracy",((b.Flight==FlightState.Grounded&&!f.Moving?s.Config.StillAccuracy:s.Config.MovingAccuracy)*100).ToString("0")+"%",y);y+=21;
            row("Shop balance",f.Credits+" credits",y);y+=22;
            for(int k=0;k<5;k++){var item=(ShopItem)k;string detail=f.Owns(item)?"Owned":item==ShopItem.Boost&&b.Team==s.Round.Attack?"Defenders":f.Credits>=s.Config.Price(item)?"Affordable":"Too expensive";row(CounterRound.Names[k],s.Config.Price(item)+"  "+detail,y);y+=20;}
            row("Last choice",f.Decision,y);return;
        }
        row("Rifle / reserve",b.RifleLoaded+" / "+b.RifleStock,y);y+=20;
        row("RPG / reserve",b.RpgLoaded+" / "+b.RpgStock,y);y+=20;
        row("Rifles on map",s.Sites.Count(p=>p.Kind==ToolKind.Rifle&&p.State==PickupState.Available)+" / "+s.Config.RifleLocations,y);y+=20;
        row("Returns · rifle / RPG",s.Config.RifleReturnSeconds+" / "+s.Config.RpgReturnSeconds+" s",y);y+=20;
        row("Carried IDs · rifle / RPG",b.RifleId+" / "+b.RpgId,y);y+=20;
        row("Local opponent",b.Target<0?"None":"Fly "+(b.Target+1),y);y+=20;
        row("Clearance / obstacle",(b.Z-b.LocalGround).ToString("0.0")+" / "+b.ObstacleCue.ToString("0.00"),y);y+=20;
        row("Lift / fire intent",b.LiftIntent.ToString("0.00")+" / "+b.FireIntent.ToString("0.00"),y);y+=20;
        row("Tool / reload intent",b.ChoiceIntent.ToString("0.00")+" / "+b.ReloadIntent.ToString("0.00"),y);y+=20;
        Ink.Label(g,(b.AcceptedAt*World.Dt).ToString("0.0")+"s "+b.LastAcceptance+" · "+b.Flight,normal,Ink.Text,x,y);y+=25;
        sub("Task learning",y);y+=23;
        row("Reward total",s.TaskTotal[i].ToString("+0.000;-0.000;0"),y);y+=20;
        row("KO credit / penalty",s.TaskCombat[i].ToString("0.00")+" / "+s.TaskPenalty[i].ToString("0.00"),y);y+=20;
        row("Budget left + / −",(s.Config.PositiveBudget-s.TaskCombat[i]).ToString("0.00")+" / "+(s.Config.PenaltyBudget+s.TaskPenalty[i]).ToString("0.00"),y);y+=20;
        row("Objective / result",s.TaskPoint[i].ToString("0.000")+" / "+s.TaskTerminal[i].ToString("0.0"),y);y+=20;
        row("Policy updates / Δmax",s.TaskUpdates[i]+" / "+s.TaskDelta[i].ToString("0.000"),y);y+=20;
        row("Advance / wait",s.TaskAdvance[i]+" / "+s.TaskWait[i],y);y+=20;
        row("Descend / continue",s.TaskDescend[i]+" / "+s.TaskContinue[i],y);y+=25;
        sub("Arena history",y);y+=24;
        foreach(var item in s.Events.Reverse().Take(6)){
            string prefix=item.Fly<0?"Arena":"F"+(item.Fly+1).ToString("00");
            Ink.Label(g,(item.Step*.02).ToString("0.0")+"s   "+prefix+"  "+item.Text,normal,Ink.Text,x,y);y+=19;
        }
    }
    protected override void Dispose(bool d){if(d){title.Dispose();section.Dispose();normal.Dispose();mono.Dispose();}base.Dispose(d);}
}
internal sealed partial class Desk : Form {
    readonly Session session;public readonly ArenaView Arena;readonly Inspector inspect;
    Button scores;
    readonly Button selector;readonly ComboBox speeds=new ComboBox();readonly Label roster=new Label();readonly Button pause,follow;
    readonly Timer timer=new Timer();readonly Stopwatch watch=Stopwatch.StartNew();long paints;double at;
    readonly ContextMenuStrip commands=new ContextMenuStrip();
    readonly FlowLayoutPanel bar=new FlowLayoutPanel();
    public Action<Desk> OnCycle;private FlyControls flyControls;
    readonly TableLayoutPanel field=new TableLayoutPanel();
    readonly Panel drawer=new Panel(),advanced=new Panel();
    readonly Label diagnostics=new Label(); Button controlsButton,advancedButton;
    int openDrawer;
    internal void SetDrawer(int kind){
        openDrawer=kind;
        int wanted=kind==1||kind==3?398:330;
        field.ColumnStyles[1].Width=kind==0?0:Math.Min(wanted,Math.Max(290,ClientSize.Width-425));
        drawer.Visible=kind!=0;advanced.Visible=kind==2;trainingPane.Visible=kind==3;if(kind==3){trainingPane.BringToFront();RefreshTraining();}
        if(flyControls!=null&&!flyControls.IsDisposed)flyControls.Visible=kind==1;
        controlsButton.Text=kind==1?"Back to match":"Fly controls";controlsButton.FlatAppearance.BorderColor=kind==1?Ink.Green:Ink.Edge;
        advancedButton.Text=kind==2?"Close advanced":"Advanced";
        if(kind==0)Arena.Focus();
    }
    internal FlyControls ShowFlyControls(){
        if(flyControls==null||flyControls.IsDisposed){
            flyControls=new FlyControls(this,session){TopLevel=false,FormBorderStyle=FormBorderStyle.None};
            flyControls.Location=Point.Empty;drawer.Controls.Add(flyControls);
            flyControls.FormClosed+=(o,e)=>SetDrawer(0);
        }
        SetDrawer(1);flyControls.Show();flyControls.BringToFront();flyControls.RefreshState();return flyControls;
    }
    public Desk(Session s) {
        session=s;AutoScaleMode=AutoScaleMode.None;Text="FlyWire Arena";Width=1340;Height=860;MinimumSize=new Size(880,560);StartPosition=FormStartPosition.CenterScreen;
        Font=Ink.Font(9);BackColor=Ink.Dark;ForeColor=Ink.Text;KeyPreview=true;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,54));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(layout);
        var top=new Panel{Dock=DockStyle.Fill,BackColor=Ink.Dark,Margin=Padding.Empty};layout.Controls.Add(top,0,0);
        var name=new Label{Text="FLYWIRE  ARENA",AutoSize=true,Font=new Font("Georgia",29,FontStyle.Bold,GraphicsUnit.Pixel),ForeColor=Ink.Text,Location=new Point(14,8)};top.Controls.Add(name);
        roster.AutoSize=true;roster.ForeColor=Ink.Amber;roster.Font=Ink.Font(10,true);roster.Location=new Point(311,18);top.Controls.Add(roster);
        bar.Dock=DockStyle.Fill;bar.WrapContents=false;bar.Padding=new Padding(10,3,0,0);bar.Margin=Padding.Empty;bar.BackColor=Ink.Panel;layout.Controls.Add(bar,0,1);
        Add("Menu",()=>Setup());pause=Add("Pause",()=>TogglePause());
        follow=Add("Follow fly",()=>ToggleChase());Add("Previous",()=>SwitchFly(-1));
        selector=Add(Vibes.Name(0)+"  ▾",()=>{var menu=new ContextMenuStrip();var rosterNow=session.Latest.Roster;
            for(int i=0;i<rosterNow.Length;i++){int slot=i;menu.Items.Add(Vibes.Name(i)+(Ink.Manual(rosterNow[i])?" · Manual":""),null,(o,e)=>SelectFly(slot));}
            menu.Closed+=(o,e)=>menu.Dispose();menu.Show(selector,0,selector.Height);});
        Add("Next",()=>SwitchFly(1));
        scores=Add("Scores",()=>{Arena.ShowScores(!Arena.Scoreboard);Arena.Focus();});
        controlsButton=Add("Fly Controls",()=>{if(openDrawer==1)SetDrawer(0);else ShowFlyControls();});
        advancedButton=Button("Advanced",()=>SetDrawer(openDrawer==2?0:2));top.Controls.Add(advancedButton);
        trainEntry=Button("Training",()=>SetDrawer(openDrawer==3?0:3));top.Controls.Add(trainEntry);
        top.Layout+=(o,e)=>{
            var advancedPosition=new Point(top.ClientSize.Width-advancedButton.Width-16,9);
            var trainingPosition=new Point(advancedPosition.X-trainEntry.Width-11,9);
            if(advancedButton.Location!=advancedPosition)advancedButton.Location=advancedPosition;
            if(trainEntry.Location!=trainingPosition)trainEntry.Location=trainingPosition;
        };
        field.Dock=DockStyle.Fill;field.Margin=Padding.Empty;field.ColumnCount=2;field.RowCount=1;field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));field.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));
        layout.Controls.Add(field,0,2);
        Arena=new ArenaView(s){Margin=Padding.Empty,TabStop=true};field.Controls.Add(Arena,0,0);
        drawer.Dock=DockStyle.Fill;drawer.AutoScroll=true;drawer.Margin=Padding.Empty;drawer.BackColor=Ink.Paper;field.Controls.Add(drawer,1,0);
        advanced.SetBounds(0,0,310,1280);advanced.BackColor=Ink.Paper;drawer.Controls.Add(advanced);
        var lab=new Label{Text="Advanced",Location=new Point(14,9),Font=Ink.Font(16,true),AutoSize=true};advanced.Controls.Add(lab);
        diagnostics.SetBounds(15,52,310,87);diagnostics.ForeColor=Ink.Muted;advanced.Controls.Add(diagnostics);
        var actions=new FlowLayoutPanel{Location=new Point(9,143),Size=new Size(300,93)};advanced.Controls.Add(actions);
        actions.Controls.Add(Button("Step 20 ms",()=>session.StepOnce()));
        speeds.DropDownStyle=ComboBoxStyle.DropDownList;speeds.Width=63;speeds.Margin=new Padding(4,5,8,0);
        speeds.Items.AddRange(new object[]{"0.25×","0.5×","1×","2×","4×"});speeds.SelectedIndex=2;speeds.SelectedIndexChanged+=(o,e)=>{if(speeds.SelectedIndex>=0)s.SpeedPercent=new[]{25,50,100,200,400}[speeds.SelectedIndex];};actions.Controls.Add(speeds);
        actions.Controls.Add(Button("Model details",()=>Details()));actions.Controls.Add(Button("Experiment ▾",()=>ExperimentMenu()));actions.Controls.Add(Button("Home view",()=>Arena.Home()));
        inspect=new Inspector(s){Dock=DockStyle.None,Location=new Point(0,238),Size=new Size(306,1020)};advanced.Controls.Add(inspect);

        BuildTraining();Arena.Pick+=i=>SelectFly(i);SetDrawer(0);Resize+=(o,e)=>{if(openDrawer!=0)SetDrawer(openDrawer);};
        KeyDown+=(o,e)=>SpectatorKey(e);
        KeyUp+=(o,e)=>{if(e.KeyCode==Keys.Tab){Arena.ShowScores(false);e.Handled=true;}};
        timer.Interval=16;timer.Tick+=(o,e)=>UpdateUi();Shown+=(o,e)=>{UpdateUi();Arena.Focus();timer.Start();if(OpenMenuAtStart)Setup();};FormClosed+=(o,e)=>{timer.Stop();commands.Dispose();EndTraining();session.Dispose();};
    }
    internal void SpectatorKey(KeyEventArgs e){if(!Arena.Focused)return;
            if(Arena.LabKey(e.KeyCode)){}
            else if(e.KeyCode==Keys.P&&Arena.TogglePhone()){}
            else if(e.KeyCode==Keys.Space&&!batchRunning)TogglePause();else if(e.KeyCode==Keys.F)ToggleChase();else if(e.KeyCode==Keys.V)Arena.ToggleFirstPerson();else if(e.KeyCode==Keys.R)Arena.Recenter();
            else if(e.KeyCode==Keys.OemOpenBrackets||e.KeyCode==Keys.OemCloseBrackets)SwitchFly(e.KeyCode==Keys.OemOpenBrackets?-1:1);
            else if(e.KeyCode==Keys.B)Arena.ToggleBuy();else if(e.KeyCode==Keys.Tab)Arena.ShowScores(true);
            else if(e.KeyCode==Keys.Escape&&Arena.CloseBuy()){}
            else if(MenuDigit(e.KeyCode)>=0&&Arena.MenuKey(MenuDigit(e.KeyCode))){}else return;
            e.SuppressKeyPress=true;
    }
    static int MenuDigit(Keys k){if(k>=Keys.D0&&k<=Keys.D9)return k-Keys.D0;if(k>=Keys.NumPad0&&k<=Keys.NumPad9)return k-Keys.NumPad0;return -1;}
    public bool OpenMenuAtStart;double lastChrome=-1;
    internal Button MakeButton(string text,Action click){var b=Button(text,click);b.AutoSize=false;return b;}
    Button Button(string text,Action click) {
        var b=new Button{Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Height=34,Padding=new Padding(8,3,8,3),FlatStyle=FlatStyle.Flat,BackColor=Ink.Paper,ForeColor=Ink.Text,Margin=new Padding(3,1,3,1)};
        b.FlatAppearance.BorderColor=Ink.Edge;b.FlatAppearance.MouseOverBackColor=Ink.C("45534B");b.FlatAppearance.MouseDownBackColor=Ink.C("4B5950");b.Click+=(o,e)=>Guard(click);return b;
    }
    Button Add(string t,Action a){var b=Button(t,a);bar.Controls.Add(b);return b;}
    void Guard(Action a){try{a();}catch(Exception e){MessageBox.Show(this,e.Message,"FlyWire Arena",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    public void SelectFly(int i){if(i<0||i>=session.Latest.Bodies.Length)return;inspect.Selected=Arena.Selected=i;
        selector.Text=Vibes.Name(i)+"  ▾";if(openDrawer==1&&flyControls!=null&&!flyControls.IsDisposed)flyControls.RefreshState();}
    public void SwitchFly(int delta){int n=session.Latest.Bodies.Length;if(n>0)SelectFly((Arena.Selected+delta+n)%n);}
    public void ToggleChase(){if(Arena.Follow)Arena.Home();else Arena.Recenter();}
    void TogglePause(){if(batchRunning)return;session.Paused=!session.Paused;}
    readonly System.Collections.Generic.Queue<object> healthTrace=new System.Collections.Generic.Queue<object>();
    double nextHealthSample;string healthIssue="";int lastUnresolved;
    void RecordHealth(double now){
        var s=session.Latest;if(s.Round==null||now<nextHealthSample)return;nextHealthSample=now+1;
        if(healthTrace.Count==90)healthTrace.Dequeue();
        healthTrace.Enqueue(new{wall=now,tick=s.Frame,sim=s.Time,phase=s.Round.Phase.ToString(),s.Round.Number,s.Round.Deadline,paints=Arena.Paints,
            session.WorkerStarted,session.WorkerFinished,session.PendingSeconds,session.Error,paused=session.Paused,
            s.NeuralMilliseconds,s.PhysicsMilliseconds,s.NeuralJobsQueued,s.NeuralJobsCompleted,
            flies=s.Round.Flies.Select((f,i)=>new{s.Roster[i].Id,s.Bodies[i].Action,f.Route,f.ChoiceSite,f.Decision,f.Working,f.Steps}).ToArray()});
        int unresolved=s.Round.Flies.Sum(f=>f.Route.Unresolved);var issue=session.Watchdog;
        if((issue!=""&&issue!=healthIssue)||unresolved>lastUnresolved){
            try{Files.JsonFile(Files.PathOf("validation/latest-counter-diagnostics.json"),healthTrace.ToArray());}
            catch(System.IO.IOException){}
        }
        healthIssue=issue;lastUnresolved=unresolved;
    }
    void UpdateUi(){if(batchRunning)RefreshTraining();if(matchMenu!=null)return;double now=watch.Elapsed.TotalSeconds;RecordHealth(now);if(now-lastChrome>=.10){RefreshChrome();lastChrome=now;}if(!batchRunning)Arena.Invalidate();if(OnCycle!=null)OnCycle(this);}
    internal void RefreshChrome() {
        var s=session.Latest;
        if(Arena.Selected>=s.Bodies.Length)SelectFly(0);
        selector.Text=Vibes.Name(Arena.Selected)+(Ink.Manual(s.Roster[Arena.Selected])?" · Manual":"")+"  ▾";
        pause.Text=session.Paused?"Resume":"Pause";scores.Visible=s.Round!=null;scores.Text=Arena.Scoreboard?"Hide scores":"Scores";follow.Text=Arena.Follow?"Overview":"Follow fly";
        pause.Enabled=!batchRunning;foreach(Control button in bar.Controls)if(button.Text=="Menu")button.Enabled=!batchRunning;advancedButton.Enabled=!batchRunning;
        roster.Text=MapCard.Name(s.Config.Map).ToUpperInvariant()+"     /     "+(s.Config.Mode==ArenaMode.CityControlPoint?"CONTROL POINT":(s.Round!=null?"BOMB DEFUSAL":s.Config.Mode==ArenaMode.ScrollLab?"TRAIN THE ALGORITHM":s.Config.Mode.ToString().ToUpperInvariant()))+(s.Config.Learning?"    Learning on":"    Learning off");
        double now=watch.Elapsed.TotalSeconds;
        speeds.SelectedIndex=Array.IndexOf(new[]{25,50,100,200,400},session.SpeedPercent);
        if(now-at>=.7){session.Video.Sample();session.Fps=(Arena.Paints-paints)/(now-at);paints=Arena.Paints;at=now;}
        if(openDrawer==2)diagnostics.Text=string.Format("{0:0.0} FPS   ·   {1:0.00}× achieved / {2:0.##}× requested\nNeural 1 ms   ·   Body 20 ms   ·   {3} flies\nMove {4:0.##}×   ·   Hit {5}   ·   Cooldown {6:0.##} s",session.Fps,session.Achieved,session.SpeedPercent/100.0,s.Bodies.Length,s.Config.MovementScale,s.Config.HitDamage,s.Config.HitInterval)+"\n"+Arena.RenderQuality;
        if(openDrawer==3)RefreshTraining();
        if(openDrawer==1&&flyControls!=null&&!flyControls.IsDisposed)flyControls.RefreshState();
        if(!batchRunning)Arena.Invalidate();if(openDrawer==2)inspect.Invalidate();
        if(session.Watchdog!="")pause.Text=session.Watchdog;
        if(openDrawer==2&&s.Round!=null){var active=s.Round.Flies[Arena.Selected];
            diagnostics.Text=string.Format("{0:0} FPS · tick {1} · {2}\nWorker {3}/{4} · pending {5:0.00}s\n{6} · blocked {7:0.0}s",session.Fps,s.Frame,s.Round.Phase,
                session.WorkerFinished,session.WorkerStarted,session.PendingSeconds,active.Route.Status,active.Route.BlockedTicks*World.Dt)+"\n"+active.Route.Reason;}

    }
    void Details(){
        var g=session.Graph;MessageBox.Show(this,string.Format("FlyWire FAFB adult female brain · snapshot 783\n\n{0:N0} neurons per fly\n{1:N0} unique directed connections\n{2:N0} measured synapses\n616 isolated neurons retained\n\nFull unthresholded Buhmann connectivity. Each fly has an independent state on the same anatomy. Effective transmitter signs, sensory encoders, readouts, learning and motor control are modeled. This brain dataset excludes the ventral nerve cord.\n\nFly Controls modulates the positive teaching impulse. The aversive impulse stays separate. Modeled stress/arousal changes left and right visual sensory gain, up to 1.35 times natural drive.\n\nData: FlyWire Consortium · CC BY-NC 4.0\nSimulation: Arena LIF 1.0 · x64 CPU\nSee MODEL.md and data/manifest.json for equations, counts and attribution.\n\nBrain step: "+FlySim.Status,g.N,g.E,g.Anatomy),"Dataset & model",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    string Choose(string ext,bool load){
        using(FileDialog f=load?(FileDialog)new OpenFileDialog():new SaveFileDialog()){
            f.Filter=ext+" files|*."+ext;f.DefaultExt=ext;f.InitialDirectory=Files.PathOf("experiments");return f.ShowDialog(this)==DialogResult.OK?f.FileName:null;}
    }
    void FileAction(string ext,bool load,Action<string> action){string path=Choose(ext,load);if(path!=null)action(path);}
    void ExperimentMenu(){
        var menu=commands;
        while(menu.Items.Count>0){var old=menu.Items[0];menu.Items.RemoveAt(0);old.Dispose();}
        Action<string,Action> item=(t,fn)=>menu.Items.Add(t,null,(o,e)=>Guard(fn));
        item(session.Latest.Config.Learning?"Disable learning":"Enable learning",()=>session.SetLearning(!session.Latest.Config.Learning));
        item("Reset learned state · Fly "+(Arena.Selected+1),()=>{if(MessageBox.Show(this,"Reset both learned readouts for Fly "+(Arena.Selected+1)+" in this match? Previously exported files are preserved.","Reset learned state",MessageBoxButtons.YesNo)==DialogResult.Yes)session.Forget(Arena.Selected);});
        item("Save selected learning…",()=>FileAction("fwm",false,p=>session.Memory(Arena.Selected,p,false)));
        item("Load selected learning…",()=>FileAction("fwm",true,p=>session.Memory(Arena.Selected,p,true)));
        menu.Items.Add(new ToolStripSeparator());
        item("Save checkpoint…",()=>FileAction("fwa",false,p=>session.Checkpoint(p,false,Arena.Selected,Arena.Follow)));
        item("Resume checkpoint…",()=>FileAction("fwa",true,p=>{session.Checkpoint(p,true);inspect.Clear();UpdateUi();SelectFly(session.World.Watched);if(session.World.Chase)Arena.Recenter();else Arena.Home();if(session.World.MigratedEquipment)MessageBox.Show(this,"This older match now uses map pickups. Former loadouts were retired. The flies kept their learning and your original save is intact.","Checkpoint updated");}));
        item("Save settings…",()=>FileAction("json",false,p=>Files.JsonFile(p,session.Latest.Config)));
        item("Start from settings…",()=>FileAction("json",true,p=>{session.Reset(Files.Read<Settings>(p),true);inspect.Clear();}));
        item("Export run & statistics",()=>{string dir=Files.PathOf("experiments/run-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));session.Export(dir);MessageBox.Show(this,dir,"Export saved");});
        item("Equipment and flight settings…",()=>{Setup();var pane=matchMenu.Controls[0];foreach(Control c in pane.Controls)if(c is Button && c.Text=="Settings"){((Button)c).PerformClick();break;}});
        item("Participant statistics",()=>Stats());
        menu.Show(Cursor.Position);
    }
    void Stats(){using(var f=new Form{Text="Participant statistics",Size=new Size(750,430),StartPosition=FormStartPosition.CenterParent}){
        var s=session.Latest;var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,AllowUserToAddRows=false,RowHeadersVisible=false};
        foreach(string col in new[]{"ID","Action","Condition","Energy","Hits","Taken","Food","Distance mm"})grid.Columns.Add(col,col);
        for(int i=0;i<s.Bodies.Length;i++){var b=s.Bodies[i];grid.Rows.Add("F"+(i+1).ToString("00"),b.Action,(100-b.Damage).ToString("0.0"),b.Energy.ToString("0.0"),b.Hits,b.Received,b.Food.ToString("0.0"),b.Distance.ToString("0.0"));}
        f.Controls.Add(grid);f.ShowDialog(this);}
    }
}
}
