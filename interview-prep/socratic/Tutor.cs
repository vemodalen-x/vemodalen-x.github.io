using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;

namespace WenZhi {
public sealed partial class Tutor {
    public Window Win;
    public Course State;
    public StackPanel Body, Skills, Tabs;
    public TextBox Editor;
    readonly string path;
    readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(400)};
    const string Ink="#183A33", Dim="#506A60", Green="#116554", Pale="#DFF0E6";
    const string Offline="本地规则核对，不调用在线大模型。判断题输入「是」或「否」，选择题输入题中选项，数字题只写结果。";
    readonly string[] Nav={"引导学习","能力地图","面试题库","","图解课堂","","私人家教","模拟面试"};
    public int View;
    string search="", notebook="";
    T Get<T>(string name) where T: FrameworkElement => (T)Win.FindName(name);
    static SolidColorBrush Brush(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    public Tutor(Course state,string file) {
        path=file; State=state;
        using(var x=Book.Resource("Window.xaml")) Win=(Window)XamlReader.Load(x);
        Body=Get<StackPanel>("Body"); Skills=Get<StackPanel>("Skills"); Tabs=Get<StackPanel>("Tabs");
        Win.SizeChanged+=(s,e)=>Get<TextBlock>("Room").Visibility=Win.Width<940?Visibility.Collapsed:Visibility.Visible;
        Win.Width=Math.Min(1240,SystemParameters.WorkArea.Width-16);
        Win.Height=Math.Min(844,SystemParameters.WorkArea.Height-18);
        Get<Button>("Archive").Click+=(s,e)=>Render(3);
        timer.Tick+=(s,e)=>Save();
        Win.Closing+=(s,e)=>{if(!Save() && MessageBox.Show("进度写入失败。仍要关闭吗？","问知",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)e.Cancel=true;};
        InitAtlas();
        InitMentor();
        profiles=InterviewProfile.Read(file==null?null:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"private","interview-profile.txt"));
        Render(ResumePage());
    }
    public bool Save() {
        timer.Stop();
        if(path==null)return true;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path+".tmp",State.Encode(),new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
            Get<TextBlock>("SaveInfo").Text="已自动保存   ·   仅在本机";
            return true;
        } catch {Get<TextBlock>("SaveInfo").Text="保存失败，请导出备份";return false;}
    }
    public static TextBlock Txt(Panel p,string text,double size=14,string color=Ink,bool bold=false,int top=0) {
        var t=new TextBlock{Text=text,FontSize=size,Foreground=Brush(color),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,top,0,0),LineHeight=Math.Ceiling(size*1.55)};
        p.Children.Add(t); return t;
    }
    static Button Btn(Panel parent,string text,Action act,bool primary=false) {
        var b=new Button{Content=text,Margin=new Thickness(0,0,9,6),Padding=new Thickness(14,9,14,9)};
        if(primary){b.Background=Brush(Green);b.Foreground=Brush("#FFFFFF");b.FontWeight=FontWeights.Bold;}
        b.Click+=(s,e)=>act();parent.Children.Add(b);return b;
    }
    static WrapPanel Row(Panel p,int top=16) {
        var row=new WrapPanel {Margin=new Thickness(0,top,0,0)};
        p.Children.Add(row);return row;
    }
    StackPanel Paper(int pad=24,string bg="#FFFFFF") {
        var p=new StackPanel();
        Body.Children.Add(new Border {Background=Brush(bg),BorderThickness=new Thickness(1),BorderBrush=Brush("#DFE7E0"),CornerRadius=new CornerRadius(15),
            Margin=new Thickness(0,16,0,0),Padding=new Thickness(pad),Child=p});
        return p;
    }
    static TextBox Input(Panel p,string value,int height,Action<string> edit) {
        var b=new TextBox { Text=value, Margin=new Thickness(0,10,0,0), Height=height, TextWrapping=TextWrapping.Wrap,AcceptsReturn=height>60,
            VerticalContentAlignment=height>60?VerticalAlignment.Top:VerticalAlignment.Center, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, MaxLength=5000 };
        b.TextChanged+=(s,e)=>edit(b.Text);p.Children.Add(b);return b;
    }
    void Header(string kicker,string title) {
        Txt(Body,kicker,13,Green,true); Txt(Body,title,26,Ink,true,5);
    }
    void Move(Action a) {a();Save();Render();}
    int ResumePage()=>State.Mock.Open?7:State.Coach.Open && (State.Stage=="intro" || !State.Atlas.Open)?6:State.Atlas.Open?4:0;
    public void Render(int v=0) {
        CancelMentor();
        StopPlayback();
        if((v==4 || v==6 || v==7) && Locked)v=0;
        State.Mock.Open=v==7;
        State.Coach.Open=v==6;
        State.Atlas.Open=v==4;
        View=v; Editor=null;
        Body.Children.Clear(); Skills.Children.Clear(); Tabs.Children.Clear();
        Get<ScrollViewer>("Scroll").ScrollToTop();
        foreach(int i in new[]{6,7,4,0,1,2}){
            int page=i;
            var b=Btn(Tabs,Nav[i],()=>Render(page));
            b.Padding=new Thickness(8,10,8,10);
            b.IsEnabled=!(Locked && (i==4 || i==6 || i==7));
            if(!b.IsEnabled)b.ToolTip="请先完成本轮诊断或测验";
            b.Background=Brush(i==v?Pale:"#FFFFFF"); b.Margin=new Thickness(0,0,6,0);
            b.FontWeight=i==v?FontWeights.Bold:FontWeights.Normal;
        }
        Get<TextBlock>("Percent").Text=State.Total+"%";
        Get<Border>("Meter").Width=194*State.Total/100.0;
        Get<TextBlock>("Target").Text=State.Target==4?"目标   4 级  ·  独立完成":"目标   5 级  ·  能教给别人";
        if(v==7){ShowInterview();return;}
        if(v==6){ShowCoach();return;}
        if(v==4){ShowAtlas();return;}
        for(int i=0;i<8;i++){
            int k=i;
            var m=State.Map[i];
            bool on=State.Focus==i && v==0 && State.Asking;
            var b=Btn(Skills,"",()=>Pick(k));b.Padding=new Thickness(11,8,11,8); b.Margin=new Thickness(0,0,0,3);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Background=Brush(on?"#2D5B50":"#123C36");
            var d=new StackPanel(); b.Content=d;
            var line=new DockPanel();d.Children.Add(line);
            var grade=Txt(line,m.Level+"/5",12,"#BDE0CE");DockPanel.SetDock(grade,Dock.Right);
            Txt(line,(i+1).ToString("00")+"   "+Book.Units[i].Name,13,"#F3FCF7",on);
            var bar=Row(d,6);
            for(int z=0;z<5;z++) bar.Children.Add(new Border{Width=30,Height=4,Margin=new Thickness(0,0,4,0),Background=Brush(z<m.Level?"#B7EEBE":"#41675E"),CornerRadius=new CornerRadius(2)});
        }
        if(v==3) Archive();
        else if(v==2) Bank();
        else if(v==1 || State.Stage=="map" || State.Stage=="done") Map();
        else if(State.Stage=="intro") Intro();
        else if(State.Stage=="rubric") Rubric();
        else Ask();
    }
    void Pick(int k) {
        if(State.Stage=="intro" || State.Stage=="done") { OpenLesson(FirstOpen(k));return; }
        if(Locked) {Render();return;}
        if(State.Ready){Render(1);return;}
        if(State.Stage=="learn" && State.Focus==k) { Render();return; }
        if(State.Stage=="learn" && (State.Tries>0 || State.Helped || State.Draft.Length>0)) {
            MessageBox.Show(Win,"请先完成当前作答，再切换模块。","保留当前练习");return;
        }
        Move(()=>State.Select(k));
    }
    void Intro() {
        Header("01    /    开始学习","从一个问题开始。");
        Txt(Body,"先回答四个由浅入深的问题，看看哪些知识你已经能独立运用。",16,Dim,false,8);
        var card=Paper(26);
        Txt(card,"AI 工程师面试    /    起点诊断",14,Green,true);
        Txt(card,"四道题，一次一道。",23,Ink,true,12);
        Txt(card,"先独立作答，诊断结束后再看能力地图。每次升级需要两次不同的独立验证。答错时，我们会先把问题拆小，再换个场景重试。",15,Dim,false,10);
        Txt(card,"选择学习目标",14,Ink,true,24);
        var r=Row(card,10);
        Btn(r,"独立完成   4 / 5",()=>Move(()=>State.Target=4),State.Target==4);
        Btn(r,"讲给别人   5 / 5",()=>Move(()=>State.Target=5),State.Target==5);
        Btn(Row(card,20),"开始诊断    →",()=>Move(State.Begin),true);
        Txt(Body,Offline,13,Dim,false,18);
        Txt(Body,"想先自由练习？从上方「面试题库」选择一道开放题。",13,Dim,false,5);
    }
    void Ask() {
        Header(State.Status(),State.Stage=="diagnostic"?State.Topic.Name:State.Stage=="exam" && State.Step==8?"综合交付案例":State.Topic.Name);
        if(State.Note.Length>0) {
            var n=Paper(15,"#E8F2EB");
            if(State.Previous.Length>0 && State.LastQuestion.Length>0) {
                if(State.Tries==0) Txt(n,State.LastQuestion,13,Dim);
                Txt(n,"上次作答   "+State.Previous,13,Dim);
            }
            Txt(n,State.Note,14,Green,true);
        }
        var p=Paper();
        Txt(p,State.Teaching?"请用自己的话讲解":State.Tries==1?"结合上面的追问，修正原题答案":"本轮问题",13,Dim,true);
        Txt(p,State.Prompt,20,Ink,true,8);
        bool open=State.Teaching;
        var caption=open?"先独立写完，再对照要点自评。":
            decimal.TryParse(State.Current.Answer,out _)?"仅输入数值   ·   回车提交":
            State.Current.Answer.Contains("/")?"输入题中选项，判断题用「是」或「否」   ·   回车提交":"按题意输入结果   ·   回车提交";
        Txt(p,caption,13,Dim,false,20);
        Editor=Input(p,State.Draft,open?135:52,s=>{State.Draft=s;timer.Stop();timer.Start();});
        var r=Row(p);
        Action submit=()=>{
            if(string.IsNullOrWhiteSpace(State.Draft)){Editor.Focus();return;}
            if(open && State.Draft.Trim().Length<25){ MessageBox.Show(Win,"至少写 25 个字，包含一个具体反例。","讲解练习");return; }
            Move(()=>State.Submit(State.Draft));
        };
        Btn(r,open?"对照讲解要点":"提交答案    →",submit,true);
        Editor.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter && (!open || Keyboard.Modifiers==ModifierKeys.Control)) { e.Handled=true;submit(); }};
        if(State.Stage=="learn") {
            Btn(r,"直接告诉我",()=>Move(()=>State.Submit(State.Draft,true)));
            if(State.Helped && State.Tries==0 && !State.Review)
                Btn(r,"看本题图解",()=>OpenLesson(Lesson.ForCard(State.Focus,State.Card)));
            if(!State.Review && !State.Teaching && !State.Helped && State.Node.First<0 && State.Node.Level<4) {
                Btn(r,State.Card%2==0?"难一点":"简单一点",()=> {
                    if(State.Draft.Length>0 && MessageBox.Show(Win,"换题会清空本题草稿，继续吗？","调整难度",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                    Move(()=>State.Change(State.Card%2==0?1:-1));
                });
            }
        } else if(State.Stage=="diagnostic") Btn(r,"暂时不会",()=>Move(()=>State.Submit("",true)));
        if(State.Stage=="learn") Txt(Body,"本级独立验证   "+(State.Node.First>=0||State.Node.Edge?1:0)+" / 2      ·      追问后答对不计独立验证",13,Dim,false,16);
        if(State.Teaching)Txt(Body,"讲解质量由你对照核查，系统不会自动判断自由文本的正确性。",13,Dim,false,8);
        Editor.Focus();
    }
    void Rubric() {
        Header("讲解自评    /    "+State.Topic.Name,"你的讲解经得起追问吗？");
        var p=Paper();Txt(p,State.Previous,15);
        Txt(p,"逐条核对，必须全部覆盖",15,Green,true,14);
        var boxes=new List<CheckBox>();
        foreach(string part in (State.Node.Level==3?State.Topic.Standard:State.Topic.Criteria).Split('；')) {
            var c=new CheckBox{Content=new TextBlock{Text=part,TextWrapping=TextWrapping.Wrap},Margin=new Thickness(0,10,0,0)};
            p.Children.Add(c);boxes.Add(c);
        }
        var r=Row(p);
        Btn(r,"确认自评",()=>{if(boxes.All(b=>b.IsChecked==true))Move(()=>State.Assess(true));else MessageBox.Show(Win,"请核实全部要点，或选择重新练习。");},true);
        Btn(r,"重新练习",()=>Move(()=>State.Assess(false)));
    }
    void Map() {
        bool done=State.Stage=="done", pick=State.Stage=="map";
        Header("能力地图    /    "+State.Total+"%",done?"综合测验已通过":pick && State.Ready?"准备好综合测验了":pick?"建议从「"+State.Topic.Name+"」开始":"八项能力，逐项验证");
        if(pick||done)Txt(Body,State.Note,14,Dim,false,5);
        var controls=Row(Body,12);
        if(!done) Btn(controls,pick?(State.Ready?"开始九题测验":"开始推荐模块"):"返回当前学习",()=>{if(pick)Move(()=>State.Select(State.Focus));else Render();},true);
        if(pick && !State.Ready)Btn(controls,"先看推荐图解",()=>OpenLesson(FirstOpen(State.Focus)));
        if(done && State.Target==4)Btn(controls,"继续挑战 5 级",()=>Move(()=>{State.Target=5; State.Select(State.Suggest());}),true);
        if(done)Btn(controls,"再做一次测验",()=>Move(State.StartExam));
        var p=Paper(19);
        for(int i=0;i<8;i++) {
            var d=new DockPanel {Margin=new Thickness(0,4,0,4)};p.Children.Add(d);
            var skill=State.Map[i]; int k=i;
            var tag=Txt(d,skill.Level>0?Book.Labels[skill.Level]+(skill.Defended?" · 含自评":""):skill.Placement<0?"待诊断":skill.Placement==1?"首答正确":"待巩固",12,Dim);
            DockPanel.SetDock(tag,Dock.Right);
            var label=Txt(d,Book.Units[i].Name,14,Ink,true);label.Width=138;
            var blocks=Txt(d,new string('█',skill.Level*2)+new string('░',10-skill.Level*2)+"  "+skill.Level+"/5",15,Green);
            blocks.FontFamily=new FontFamily("Consolas");
            if(!Locked){
                var route=Lesson.Routes[k];
                var r=Row(p,2);
                ActionBtn(r,"图解自测  "+route.Count(id=>Progress.Solved[id])+" / "+route.Length+"   →   "+Lesson.All[FirstOpen(k)].Topic,()=>OpenLesson(FirstOpen(k)));
                ActionBtn(r,"模拟面试 · "+Book.Units[k].Name,()=>ResumeMock(k));
                int weak=Lesson.ReviewLesson(k,skill.Weak);
                if(weak>=0)ActionBtn(r,"补弱  ·  "+Lesson.All[weak].Topic,()=>OpenLesson(weak));
            }
            if(skill.Weak.Length>0)Txt(p,"回看   ·   "+skill.Weak,12,Dim,false,1);
        }
        Txt(Body,"0 未掌握   /   1 有印象   /   2 能跟上   /   3 借助完成   /   4 独立完成   /   5 能教给别人",12,Dim,false,13);
        if(pick && !State.Ready)Txt(Body,"也可以从左侧选择另一项开始。",13,Green,false,8);
        if(done && State.Map.Any(m=>m.Miss>0))Txt(Body,"优先复盘   ·   "+string.Join("、",State.Map.Select((m,i)=>new{m,i}).Where(a=>a.m.Miss>0).OrderByDescending(a=>a.m.Miss).Take(3).Select(a=>Book.Units[a.i].Name+"（"+a.m.Miss+" 次失误）")),14,Green,true,16);
    }
    void Bank() {
        Header("自由练习    /    "+Book.Bank.Count+" 题","面试题库");
        Txt(Body,"按关键词或编号搜索，例如 FDE-Q025、LRU、量化。自由练习不改变等级。",14,Dim,false,5);
        var p=Paper();
        var count=new TextBlock{Margin=new Thickness(0,10,0,10),Foreground=Brush(Dim)};
        var list=new ListBox{Height=294,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        Action filter=()=>{
            list.Items.Clear();
            foreach(string q in Book.Bank.Where(s=>s.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0))
                list.Items.Add(new TextBlock{Text=q,FontSize=14,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(5,8,12,8)});
            count.Text="找到 "+list.Items.Count+" 题";
            if(list.Items.Count>0)list.SelectedIndex=0;
        };
        var input=Input(p,search,48,s=>{search=s.Trim();filter();});
        p.Children.Add(count);p.Children.Add(list);filter();
        Action choose=()=>{if(list.SelectedItem is TextBlock q){notebook=""; Free(q.Text,0);}};
        list.MouseDoubleClick+=(s,e)=>choose(); var buttons=Row(p);Btn(buttons,"练习选中题",choose,true);
        if(!Locked)Btn(buttons,"DeepTutor 模拟面试",()=>{
            if(list.SelectedItem is TextBlock q){
                string code=q.Text.Split(' ')[0];
                OpenMock(Interviews.MapBank(code),code);
            }
        });
        input.Focus();
    }
    void Free(string q,int n) {
        Body.Children.Clear(); Get<ScrollViewer>("Scroll").ScrollToTop();
        Header("自由练习   /   "+(n+1)+" · 4","口头演练");
        var p=Paper();
        var qs=new[]{q,"你的结论依赖的哪条假设最容易失效？","给出一个让先前方案失效的具体输入，你会看到什么现象？","如果只能补一项验证，你会用什么结果决定是否交付？"};
        Txt(p,qs[n],18,Ink,true);
        if(n>0)Txt(p,"原题  ·  "+q,13,Dim,false,14);
        Txt(p,"练习纸仅在本轮保留，退出前可以复制。",12,Dim,false,14);
        var draft=Input(p,notebook,180,s=>notebook=s);
        var r=Row(p);
        if(n<3) Btn(r,"下一问",()=>Free(q,n+1),true);
        Btn(r,"复制练习纸",()=>Copy(q+"\n"+notebook));
        Btn(r,"返回题库",()=>Render(2));draft.Focus();
    }
    void Copy(string s) {
        try { Clipboard.SetText(s); Get<TextBlock>("SaveInfo").Text="已复制到剪贴板"; }
        catch {MessageBox.Show(Win,"剪贴板正忙，请重试。");}
    }
    void Archive() {
        Header("本机存储    /    JSON","带走你的学习进度");
        var p=Paper();
        Txt(p,"备份包含等级、薄弱题、复习计划、家教手记、面试问答和草稿，可能包含履历细节。请勿公开分享。",15);
        Txt(p,"本机位置   "+path,13,Dim,false,12);
        var r=Row(p);
        Btn(r,"复制进度",()=>Copy(State.Encode()));
        Btn(r,"导出文件",()=>{
            var d=new Microsoft.Win32.SaveFileDialog{Filter="学习进度|*.json",FileName="问知进度-"+DateTime.Now.ToString("yyyyMMdd")+".json"};
            if(d.ShowDialog(Win)==true)try{ File.WriteAllText(d.FileName,State.Encode()); }catch{ MessageBox.Show(Win,"导出失败，请选择可写文件夹。"); }
        });
        Txt(p,"粘贴备份或选择已有的 JSON 文件",14,Ink,true,14);
        var box=Input(p,"",90,s=>{});box.MaxLength=2000000;
        var actions=Row(p);
        Btn(actions,"选择文件",()=>{
            var d=new Microsoft.Win32.OpenFileDialog{Filter="学习进度|*.json"};
            if(d.ShowDialog(Win)==true)try{
                if(new FileInfo(d.FileName).Length>8000000)throw new InvalidDataException();
                box.Text=File.ReadAllText(d.FileName);
            }catch{MessageBox.Show(Win,"读取失败，请检查文件。");}
        });
        Btn(actions,"恢复进度",()=>{
            try {
                var saved=Course.Decode(box.Text);
                if(MessageBox.Show(Win,"用备份替换当前进度？建议先导出本机进度。","确认恢复",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                    {State=saved; Render(ResumePage());Save();}
            }catch{MessageBox.Show(Win,"进度格式不正确或不兼容。");}
        },true);
        Btn(actions,"返回",()=>Render());
        Txt(Body,"教学流程参考 Jane Street · socratic-tutor。开放讲解采用自评，不能替代人工面试。",13,Dim,false,16);
    }
    [STAThread] public static int Main(string[] args) {
        var app=new Application();
        if(args.Length==2 && args[0]=="--mentor-check")return Checks.Live(app,args[1]);
        if(args.Length==2 && args[0]=="--interview-check")return Checks.Live(app,args[1],true);
        if(args.Length==2 && args[0]=="--profile-live")return Checks.Live(app,args[1],true,true);
        if(args.Length==2 && args[0]=="--private-audit" && int.TryParse(args[1],out int run) && run>0)
            return Checks.Live(app,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"private","audit-"+run),true,true,true);
        if(args.Length==1 && args[0]=="--profile-check")
            return InterviewProfile.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"private","interview-profile.txt")).All(p=>p!=null)?0:1;
        if(args.Length>0 && args[0]=="--check") return Checks.Run(args.Length>1?args[1]:"");
        using(var guard=new Mutex(true,@"Local\WenZhiTutor_01",out bool first)) {
            if(!first){MessageBox.Show("问知已经打开，请切换到原来的窗口。","问知");return 0;}
            try {
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WenZhiTutor","progress.json");
                Course c=new Course();
                if(File.Exists(path))try{c=Course.Decode(File.ReadAllText(path));}
                catch {
                    try{c=Course.Decode(File.ReadAllText(path+".bak"));}
                    catch{MessageBox.Show("进度文件损坏。将保留原件，请在备份页手动恢复。","问知");}
                    File.Move(path,path+"."+DateTime.UtcNow.Ticks+".invalid");
                }
                var t=new Tutor(c,path);return app.Run(t.Win);
            }catch(Exception e){MessageBox.Show(e.Message,"问知启动失败"); return 1;}
        }
    }
}
}
