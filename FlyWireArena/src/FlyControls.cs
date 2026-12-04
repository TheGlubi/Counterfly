using System;
using System.Drawing;
using System.Windows.Forms;

namespace FlyWireArena {
internal sealed class FlyControls : Form {
    readonly Desk desk;readonly Session session;
    internal readonly ComboBox Parameter=new ComboBox();
    internal readonly RadioButton Temporary=new RadioButton(),UntilReset=new RadioButton();
    internal readonly NumericUpDown Amount=new NumericUpDown(),Duration=new NumericUpDown();
    internal readonly Button Apply,Remove,Clear;
    readonly Label heading,help,effective,state,amountCaption,durationCaption,extra;
    readonly Button more;
    string boundId;int boundParameter=-1;bool syncing,expanded;
    SignalTarget Target{get{return Parameter.SelectedIndex==0?SignalTarget.Appetitive:SignalTarget.Arousal;}}
    Label Caption(string value,int y,int height,float size=10,bool bold=false){
        var l=new Label{Text=value,Font=Ink.Font(size,bold),ForeColor=Ink.Text};l.SetBounds(22,y,343,height);Controls.Add(l);return l;
    }
    void AddControl(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
    public FlyControls(Desk owner,Session s){
        desk=owner;session=s;TopLevel=false;FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(369,590);BackColor=Ink.Paper;ForeColor=Ink.Text;Font=Ink.Font(10);
        heading=Caption("",17,38,17,true);
        Caption("Signal to adjust",65,23,10,true);Parameter.DropDownStyle=ComboBoxStyle.DropDownList;
        Parameter.Items.AddRange(new object[]{"Dopamine-related learning","Modeled stress / arousal"});AddControl(Parameter,22,91,340,32);
        help=Caption("",131,44);help.ForeColor=Ink.Muted;
        effective=Caption("",182,31,14,true);state=Caption("",216,40);state.ForeColor=Ink.Amber;
        Temporary.Text="Temporary";UntilReset.Text="Until reset";AddControl(Temporary,22,267,142,32);AddControl(UntilReset,185,267,144,32);
        amountCaption=Caption("",314,36,10,true);amountCaption.Width=172;
        durationCaption=Caption("Sim duration (s)",314,36,10,true);durationCaption.Left=197;durationCaption.Width=168;
        Amount.DecimalPlaces=2;Amount.Increment=.05m;Amount.Minimum=-1;Amount.Maximum=1;
        Duration.DecimalPlaces=2;Duration.Increment=.5m;Duration.Minimum=.02m;Duration.Maximum=600;Duration.Value=3;
        AddControl(Amount,22,351,156,32);AddControl(Duration,197,351,162,32);
        Apply=desk.MakeButton("Apply",()=>Submit(false));Ink.Primary(Apply);
        Remove=desk.MakeButton("Remove this change",()=>Submit(true));
        AddControl(Apply,22,403,100,37);AddControl(Remove,131,403,230,37);
        more=desk.MakeButton("More details",()=>{expanded=!expanded;RefreshState();});
        AddControl(more,22,458,140,38);more.Padding=Padding.Empty;
        Clear=desk.MakeButton("Clear manual changes",()=>session.Intervene(boundId,Target,new Adjustment(),true));
        AddControl(Clear,171,458,191,38);Clear.Padding=Padding.Empty;Clear.Font=Ink.Font(9);
        extra=Caption("",504,196,9);extra.ForeColor=Ink.Muted;
        Temporary.CheckedChanged+=(o,e)=>EditMode();UntilReset.CheckedChanged+=(o,e)=>EditMode();
        Parameter.SelectedIndexChanged+=(o,e)=>RefreshState();Parameter.SelectedIndex=0;
    }
    void EditMode(){
        Amount.Minimum=Temporary.Checked?-1:0;amountCaption.Text=Temporary.Checked?"Change (−1 to +1)":"Hold value (0 to 1)";
        Duration.Visible=durationCaption.Visible=Temporary.Checked;
    }
    void Submit(bool remove){
        if(syncing)return;
        var a=remove?new Adjustment():Adjustment.Make(Temporary.Checked?InterventionMode.Temporary:InterventionMode.Persistent,(double)Amount.Value,(double)Duration.Value);
        session.Intervene(boundId,Target,a);RefreshState();
    }
    public void RefreshState(){
        if(Parameter.SelectedIndex<0)return;
        var s=session.Latest;int i=Math.Min(desk.Arena.Selected,s.Bodies.Length-1);var b=s.Bodies[i];var f=s.Roster[i];var channel=f.Channel(Target);
        if(boundId!=f.Id||boundParameter!=Parameter.SelectedIndex){
            syncing=true;boundId=f.Id;boundParameter=Parameter.SelectedIndex;
            var a=channel.Pending??channel.Active;Temporary.Checked=a.Mode!=InterventionMode.Persistent;UntilReset.Checked=!Temporary.Checked;
            EditMode();Amount.Value=a.Mode==InterventionMode.Natural?.10m:(decimal)a.Value;
            Duration.Value=(decimal)(a.Duration>0?a.Duration*World.Dt:3);syncing=false;
        }
        heading.Text=Ink.FlyName(i,b.Team);
        help.Text=Target==SignalTarget.Appetitive?"Adjusts the positive input this fly learns from.":"Changes the strength of this fly’s visual sensory input.";
        effective.Text="Effective value   "+channel.Effective.ToString("0.000");
        state.Text=channel.Pending!=null?"Queued for next step · "+Describe(channel.Pending):Describe(channel.Active);
        Remove.Enabled=channel.Active.Mode!=InterventionMode.Natural||channel.Pending!=null;
        Clear.Enabled=Ink.Manual(f);Apply.Enabled=s.Result=="";
        state.Text+=(channel.Clamped?" · clamped":"");
        more.Text=expanded?"Hide details":"More details";extra.Visible=expanded;
        if(expanded){
            string rule=Target==SignalTarget.Appetitive
                ?"Learning drive = positive teaching input − aversive input. Recent neural activity sets which weights change."
                :"Natural target = 0.55 × opponent proximity + 0.35 × nociceptive input + 0.10 × fatigue. Visual gain = 1 + 0.35 × effective arousal.";
            extra.Text=string.Format("Natural {0:0.000}   ·   Draft effective {1:0.000}\nNormalized range 0–1. Temporary offsets fade by remaining time / original duration.\n{2}\n{3}   ·   ID {4}\nClearing changes keeps learned weights.",channel.Natural,World.Clamp(Temporary.Checked?channel.Natural+(double)Amount.Value:(double)Amount.Value),rule,b.Out?"Inactive":desk.Arena.Follow?"Camera following":"Overview",f.Id.Substring(0,8));
        }
        Height=expanded?705:510;
    }
    static string Describe(Adjustment a){
        if(a.Mode==InterventionMode.Natural)return "Natural · no manual change";
        if(a.Mode==InterventionMode.Persistent)return "Manual · hold "+a.Value.ToString("0.00")+" until reset";
        return "Manual · "+a.Value.ToString("+0.00;-0.00;0")+" · "+(a.Remaining*World.Dt).ToString("0.00")+" s left";
    }
}
}
