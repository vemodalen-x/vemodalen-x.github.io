using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WenZhi {
public sealed class AtlasProgress {
    public int Module=6;
    public bool Open=true;
    public int[] Scene=new int[Lesson.All.Length], Path=new int[Lesson.All.Length];
    public bool[] Solved=new bool[Lesson.All.Length];
    public bool Valid(){
        int n=Scene?.Length??0;
        if(n<8 || n>Lesson.All.Length || Module<0 || Module>=n || Path?.Length!=n || Solved?.Length!=n)return false;
        if(!Enumerable.Range(0,n).All(i=>Scene[i]>=0 && Scene[i]<=3 && Path[i]>=0 && Path[i]<=2 && (Scene[i]!=3 || Path[i]!=0)))return false;
        // Append-only IDs: the first eight slots are the original desktop courses.
        Array.Resize(ref Scene,Lesson.All.Length);
        Array.Resize(ref Path,Lesson.All.Length);
        Array.Resize(ref Solved,Lesson.All.Length);
        return true;
    }
}
public sealed class Lesson {
    public string Name, Title, Keywords, Code;
    public string[][] Frames;
    public Item Quiz;
    public int Right=>int.Parse(Frames[3][6]);
    public int Unit;
    public string Topic, Cards;
    public string[] Art;
    static string[] Chunks(string file)=>Book.Text(file).Trim().Split(new[]{'#'},StringSplitOptions.RemoveEmptyEntries);
    public static readonly Lesson[] All=Chunks("Lessons.txt").Select((chunk,i)=>new Lesson(chunk,i))
        .Concat(Chunks("Labs.txt").Select(chunk=>new Lesson(chunk))).ToArray();
    // Display order is independent of saved IDs. Use concept names to make the syllabus reviewable.
    public static readonly int[][] Routes=new[]{
        "相对变化/曝光与使用率/合并成功率/串行预算/关键路径/消融与归因/个人贡献",
        "卷积与步长/掩码重叠/透明度合成/遮挡与跟踪/连续帧触发/平滑与滞后/配对盲评",
        "隔离验证集/过拟合诊断/混淆矩阵/概率校准/抽样盲区/分层加权/标注净成本",
        "输入对齐/量化与饱和/反量化/逐层对拍/张量内存/帧预算",
        "集合与去重/切片边界/别名与浅拷贝/LRU 淘汰/哈希与链表/按字节淘汰/缓存有效性",
        "错误率分母/日志完整性/代理信号/灰度发布/流量与指标/整包回滚",
        "超时与回查/工作流与自主性/因果注意力/KV 缓存/检索还是生成/检索与撤权/工具确认/请求与参数/并发争抢/断点恢复/任务验收/重复评测",
        "需求访谈/数据出域/基线可比性/分派与采纳/中位数与慢单/试点净收益/试点停止线/运营交接"
    }.Select((line,u)=>line.Split('/').Select(topic=>Array.FindIndex(All,l=>l.Unit==u && l.Topic==topic)).ToArray()).ToArray();
    public static int ReviewLesson(int unit,string weak){
        int card=Book.Units[unit].Items.FindIndex(item=>item.Question==weak || item.Alternate?.Question==weak);
        return card<0?-1:ForCard(unit,card);
    }
    public static int ForCard(int unit,int card)=>Routes[unit].Single(i=>All[i].Cards.Contains(card.ToString()));
    Lesson(string chunk,int unit) {
        Unit=unit;
        Topic=new[]{"关键路径","遮挡与跟踪","分层加权","反量化","LRU 淘汰","流量与指标","超时与回查","试点净收益"}[unit];
        Cards=new[]{"6","2","579","089","249","3689","03","39"}[unit];
        var lines=chunk.Trim().Replace("\r","").Split('\n');
        if(lines.Length!=6 || !lines.Take(5).Select(s=>s.Split('|').Length).SequenceEqual(new[]{4,4,4,6,7}))
            throw new InvalidDataException("课件条目不完整");
        var head=lines[0].Split('|');
        Name=head[0];Title=head[1];Keywords=head[2];Code=head[3];
        Frames=lines.Skip(1).Take(4).Select(s=>s.Split('|')).ToArray();
        Quiz=new Item(lines[5]);
    }
    Lesson(string chunk) {
        var rows=chunk.Trim().Replace("\r","").Split('\n').Select(l=>l.Split('|')).ToArray();
        if(!rows.Select(r=>r.Length).SequenceEqual(new[]{6,4,4,3,4}) || rows.SelectMany(r=>r).Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("图解课件格式错误："+rows[0][0]);
        var h=rows[0];var a=rows[1];var p=rows[2];var r=rows[3];
        Unit=int.Parse(h[0]);Name=Book.Units[Unit].Name;Topic=h[1];Code=h[2];Cards=h[3];Keywords=h[4];Art=h[5].Split(',');
        Title=a[0];Quiz=new Item(string.Join("|",rows[4]));
        bool first=p[3]=="0";
        var labels=Art[0]=="flow"?new[]{Art[1],Art[2]}:
            Art[0]=="bar"?new[]{Art[1]+" · "+Art[2]+" "+Art[5],Art[3]+" · "+Art[4]+" "+Art[5]}:
            Art[0]=="seq"?new[]{"从左到右观察输入","标出符合条件的位置"}:
            Art[0]=="matrix"?new[]{"基线：全部预测为负","换成有误报和漏检的模型"}:
            Art[0]=="mask"?new[]{"先画预测区域","叠加真值，标出交集"}:
            Art[0]=="alias"?new[]{"三个位置，一份数据","通过第一个引用修改数据"}:
            Art[0]=="race"?new[]{"两个执行器，同一请求","两次查询都先于写入"}:
            Art[0]=="links"?new[]{"字典指向链表节点","访问 B，定位它的前驱与后继"}:
            new[]{"先确定两个输入",Art[1]+"占 "+Art[5]+"%"};
        Frames=new[]{
            new[]{"观察",labels[0],a[1],a[3]},
            new[]{"变化",labels[1],a[2],a[3]},
            new[]{"预测",p[0],a[1]+a[2],a[3],p[1],p[2]},
            new[]{"对照",(first?"成立：":"再想想：")+p[1],r[0],(first?"再想想：":"成立：")+p[2],r[1],r[2],p[3]}
        };
    }
}
public sealed partial class Tutor {
    AtlasProgress Progress=>State.Atlas;
    int Module=>Progress.Module;
    int Scene=>Progress.Scene[Module];
    int Choice=>Progress.Path[Module]-1;
    Lesson LessonNow=>Lesson.All[Module];
    bool Locked=>State.Stage=="exam" || State.Stage=="diagnostic" || State.Review || State.Stage=="rubric";
    const string Blue="#2858BE", Sky="#E8EFFF", Muted="#586C80";
    readonly DispatcherTimer show=new DispatcherTimer {Interval=TimeSpan.FromSeconds(8)};
    SpeechSynthesizer voice;
    Prompt reading;
    bool running, speaking, reduced;
    string query="";
    Grid lessonLayout;
    Border explainer;
    StackPanel media;
    TextBox finder;
    Viewbox diagram;
    TextBlock lessonTitle;
    bool small;
    void InitAtlas(){
        reduced=!SystemParameters.ClientAreaAnimation;
        show.Tick+=(s,e)=>{if(running)AdvanceAuto();};
        Win.Closed+=(s,e)=>{StopPlayback();voice?.Dispose();};
        Win.PreviewKeyDown+=(s,e)=>{
            if(View!=4)return;
            if(e.Key==Key.K && Keyboard.Modifiers==ModifierKeys.Control) {
                finder.Focus();finder.SelectAll();e.Handled=true;return;
            }
            if(Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is Slider)return;
            e.Handled=LessonKey(e.Key);
        };
        Win.SizeChanged+=(s,e)=>{
            Get<TextBlock>("Room").Visibility=Win.ActualWidth<985?Visibility.Collapsed:Visibility.Visible;
            if(View==4 && lessonLayout!=null)LayoutLesson(lessonLayout.ActualWidth);
        };
    }
    public bool LessonKey(Key key){
        if(View!=4)return false;
        if(key==Key.Left && Scene>0)Seek(Scene-1);
        else if(key==Key.Right && Scene<2)Seek(Scene+1);
        else if(key==Key.Space && Scene<2 && !(Keyboard.FocusedElement is Button))TogglePlay();
        else return false;
        return true;
    }
    void StopPlayback(){
        running=false;show.Stop();
        if(reading!=null){reading=null;voice?.SpeakAsyncCancelAll();}
    }
    bool ConfigureVoice(){
        if(voice!=null)return true;
        try{
            voice=new SpeechSynthesizer();
            var cn=voice.GetInstalledVoices().First(v=>v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName=="zh");
            voice.SelectVoice(cn.VoiceInfo.Name);
            voice.SpeakCompleted+=(s,e)=>Win.Dispatcher.BeginInvoke(new Action(()=>{
                if(e.Prompt!=reading || e.Cancelled)return;
                reading=null;
                if(e.Error!=null){speaking=false;StopPlayback();UpdateScene();return;}
                if(running)AdvanceAuto();
            }));
            return true;
        }catch{voice?.Dispose();voice=null;return false;}
    }
    void TogglePlay(){
        if(running){StopPlayback();UpdateScene();return;}
        if(Scene>=2)return;
        running=true; UpdateScene(); StartClock();
    }
    void StartClock(){
        if(speaking && ConfigureVoice()){
            try{reading=voice.SpeakAsync(Headline()+"。"+Explanation());return;}
            catch{speaking=false;}
        }
        if(running)show.Start();
    }
    public void AdvanceAuto(){
        if(!running || View!=4 || Scene>=2){StopPlayback();return;}
        Seek(Scene+1,true);
    }
    void Seek(int at,bool auto=false) {
        if(at<0 || at>3 || (at==3 && Choice<0))return;
        StopPlayback(); Progress.Scene[Module]=at;
        running=auto && at<2;
        UpdateScene();Save();
        if(auto || speaking)StartClock();
    }
    void Decide(int path){Progress.Path[Module]=path+1;Seek(3);}
    public void OpenLesson(int index){
        if(Locked)return;
        Progress.Module=index; query=""; Render(4);Save();
    }
    string Headline()=>LessonNow.Frames[Scene][Scene==3?1+Choice*2:1];
    string Explanation()=>LessonNow.Frames[Scene][Scene==3?2+Choice*2:2];
    string Tip()=>LessonNow.Frames[Scene][Scene==3?5:3];
    void LessonMenu(){
        Skills.Children.Clear();
        Txt(Skills,"搜索概念   ·   Ctrl + K",12,"#BBDBCC",true);
        finder=Input(Skills,query,39,s=>{query=s.Trim();FilterLessons();});
        finder.FontSize=13;finder.Padding=new Thickness(8,2,8,2);
        finder.KeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){finder.Clear();e.Handled=true;}
            else if(e.Key==Key.Enter && Skills.Children.Count>2 && Skills.Children[2] is Button b){
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); e.Handled=true;
            }
        };
        FilterLessons();
    }
    int UnitIndex=>LessonNow.Unit;
    int[] Route=>Lesson.Routes[UnitIndex];
    int Ordinal=>Array.IndexOf(Route,Module);
    int FirstOpen(int u){
        var route=Lesson.Routes[u];
        return route.Where(i=>!Progress.Solved[i]).DefaultIfEmpty(route[0]).First();
    }
    Button MenuRow(string label,string info,bool active,bool sub,Action pick){
        var b=Btn(Skills,"",pick);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Background=Brush(active?"#D9F5E6":sub?"#174740":"#123C36");
        b.Margin=new Thickness(0,sub?2:4,0,0);b.Padding=new Thickness(sub?12:7,6,7,6);
        var row=new DockPanel();b.Content=row;
        DockPanel.SetDock(Txt(row,info,12,active?Green:"#B4D9C8"),Dock.Right);
        Txt(row,label,13,active?Ink:sub?"#D8EDE5":"#F7FCFA",active||!sub);
        return b;
    }
    void FilterLessons(){
        Skills.Children.RemoveRange(2,Skills.Children.Count-2);
        bool searching=query.Length!=0;
        for(int unit=0;unit<8;unit++){
            int u=unit;var route=Lesson.Routes[u];
            if(!searching){
                MenuRow((u==UnitIndex?"▾  ":"›  ")+Book.Units[u].Name,route.Count(i=>Progress.Solved[i])+"/"+route.Length,
                    false,false,()=>OpenLesson(FirstOpen(u)));
                if(u!=UnitIndex)continue;
            }
            int n=0;
            foreach(int k in route){
                n++;
                var l=Lesson.All[k];
                if(searching && (l.Name+" "+l.Topic+" "+l.Keywords+" "+l.Title+" "+l.Code).IndexOf(query,StringComparison.OrdinalIgnoreCase)<0)continue;
                var b=MenuRow((searching?"":n.ToString("00")+"  ")+l.Topic,
                    Progress.Solved[k]?"✓":Progress.Scene[k]>0?(Progress.Scene[k]+1)+"/4":"",k==Module,true,()=>OpenLesson(k));
                b.ToolTip=Book.Units[u].Name+" · "+l.Title;
                if(k==Module && !searching)b.Loaded+=(s,e)=>{if(!finder.IsKeyboardFocusWithin)b.BringIntoView();};
            }
        }
        if(Skills.Children.Count==2)Txt(Skills,"未找到课程。试试 LRU 或量化。",13,"#D5EDDF",false,12);
    }
    static Border Tile(UIElement child,int pad=16,string background="#FFFFFF"){
        return new Border{Child=child,CornerRadius=new CornerRadius(16),Background=Brush(background),
            Padding=new Thickness(pad),BorderBrush=Brush("#DCE5ED"),BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Top};
    }
    static Button ActionBtn(Panel row,string text,Action act,bool strong=false){
        var b=Btn(row,text,act);
        b.Background=Brush(strong?Blue:"#EFF4FA");b.Foreground=Brush(strong?"#FFFFFF":"#344E70");
        b.FontSize=13;b.Padding=new Thickness(12,8,12,8);b.MinHeight=37;b.Margin=new Thickness(0,0,6,5);
        return b;
    }
    void ShowAtlas(){
        LessonMenu();
        var heading=new DockPanel();Body.Children.Add(heading);
        var opts=new WrapPanel();DockPanel.SetDock(opts,Dock.Right);heading.Children.Add(opts);
        var sound=ActionBtn(opts,speaking?"关闭朗读":"中文朗读",()=>{
            StopPlayback();
            if(!speaking && !ConfigureVoice()){MessageBox.Show(Win,"系统没有可用的中文语音。你仍可逐步阅读图解。","中文朗读");UpdateScene();return;}
            speaking=!speaking;Render(4);if(speaking)StartClock();
        },speaking);
        sound.ToolTip="使用 Windows 本地中文语音，开关只在本次运行生效";
        ActionBtn(opts,reduced?"开启动效":"减少动态",()=>{reduced=!reduced;Render(4);});
        Txt(heading,Book.Units[UnitIndex].Name+"    /    第 "+(Ordinal+1)+" / "+Route.Length+" 课    "+LessonNow.Topic,13,Blue,true,6);
        lessonTitle=Txt(Body,LessonNow.Title,24,"#182F47",true,1);
        media=new StackPanel(); explainer=Tile(new StackPanel(),18);
        lessonLayout=new Grid {Margin=new Thickness(0,16,0,0)};
        lessonLayout.ColumnDefinitions.Add(new ColumnDefinition());
        lessonLayout.ColumnDefinitions.Add(new ColumnDefinition());
        lessonLayout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        lessonLayout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        lessonLayout.Children.Add(media);lessonLayout.Children.Add(explainer);
        Body.Children.Add(lessonLayout);
        lessonLayout.SizeChanged+=(s,e)=>{if(s==lessonLayout)LayoutLesson(e.NewSize.Width);};
        LayoutLesson(Body.ActualWidth>0?Body.ActualWidth:Win.Width-306);
        UpdateScene();
    }
    void LayoutLesson(double width){
        bool stack=width<805;
        small=stack || (Win.ActualHeight>0?Win.ActualHeight:Win.Height)<710;
        lessonTitle.FontSize=small?20:24;
        if(diagram!=null)diagram.MaxHeight=small?197:295;
        lessonLayout.Margin=new Thickness(0,small?8:16,0,0);
        lessonLayout.ColumnDefinitions[1].Width=new GridLength(stack?0:Math.Min(311,width*.319));
        Grid.SetColumn(explainer,stack?0:1);Grid.SetRow(explainer,stack?1:0);
        explainer.Margin=stack?new Thickness(0,14,0,0):new Thickness(14,0,0,0);
    }
    void UpdateScene(){
        var data=LessonNow; var frame=data.Frames[Scene];
        var focus=Keyboard.FocusedElement as Button;
        bool keyboard=focus!=null && lessonLayout.IsAncestorOf(focus);
        media.Children.Clear();
        var main=new StackPanel(); media.Children.Add(Tile(main,18));
        var top=new DockPanel();main.Children.Add(top);
        var position=Txt(top,(Scene+1).ToString("00")+"   /   04",13,Muted,true);
        DockPanel.SetDock(position,Dock.Right);
        Txt(top,Scene==2?"轮到你判断":Scene==3?(Choice==data.Right?"判断正确":"看看另一条路径"):"场景   ·   "+frame[0],13,Scene==3 && Choice!=data.Right?"#A14E22":Blue,true);
        Txt(main,Headline(),18,"#152C44",true,6);
        var board=SceneArt.Make(Module,Scene,Choice,!reduced);
        diagram=new Viewbox{Child=board,Stretch=Stretch.Uniform,MaxHeight=small?197:295,Margin=new Thickness(0,8,0,6)};
        main.Children.Add(diagram);
        var steps=new UniformGrid{Columns=4,Rows=1};
        main.Children.Add(steps);
        for(int i=0;i<4;i++){
            int k=i;
            var link=ActionBtn(steps,(i+1)+"  "+data.Frames[i][0],()=>Seek(k),i==Scene);
            link.IsEnabled=i!=3 || Choice>=0;link.Padding=new Thickness(3,6,3,6);
        }
        var actions=Row(main,8);
        var prev=ActionBtn(actions,"← 上一步",()=>Seek(Scene-1));prev.IsEnabled=Scene>0;
        Button next;
        if(Scene<=1){
            ActionBtn(actions,running?"暂停":"自动播放",TogglePlay);
            next=ActionBtn(actions,"下一步 →",()=>Seek(Scene+1),true);
        }else{
            next=ActionBtn(actions,data.Frames[2][4],()=>Decide(0),Scene==3 && Choice==0);
            ActionBtn(actions,data.Frames[2][5],()=>Decide(1),Scene==3 && Choice==1);
        }
        if(keyboard && !running)next.Focus();
        var notes=(StackPanel)explainer.Child;notes.Children.Clear();
        Txt(notes,"这一步发生了什么",16,"#16304A",true);
        Txt(notes,Explanation(),14,"#384E63",false,9);
        var tip=new StackPanel();var callout=Tile(tip,12,"#EAF6F0");callout.Margin=new Thickness(0,14,0,14);
        notes.Children.Add(callout);
        Txt(tip,Scene==2?"想一想":"观察要点",12,Green,true);
        Txt(tip,Tip(),13,"#204D40",false,4);
        bool interactive=Scene==3 && Experiment(notes);
        if(!interactive)Txt(notes,"场景目录",14,Ink,true);
        for(int i=0;!interactive && i<4;i++){
            int k=i;
            string text=i==3 && Choice<0?"选择后查看结果":data.Frames[i][i==3?1+Choice*2:1];
            var jump=ActionBtn(notes,"",()=>Seek(k));jump.IsEnabled=i!=3 || Choice>=0;
            jump.Content=new TextBlock{Text=(i+1)+"   "+text,TextWrapping=TextWrapping.Wrap,FontSize=13};
            jump.HorizontalContentAlignment=HorizontalAlignment.Left;jump.HorizontalAlignment=HorizontalAlignment.Stretch;
            jump.Background=Brush(i==Scene?Sky:"#FFFFFF");jump.Foreground=Brush(i==Scene?Blue:Muted);
            jump.Margin=new Thickness(0,4,0,0);jump.Padding=new Thickness(6,6,6,6);
        }
        var after=Row(media,12);
        if(Scene==3)ActionBtn(after,"换题自测 →",QuickCheck,true);
        ActionBtn(after,"模拟面试",()=>OpenMock(Module));
        ActionBtn(after,"面试追问  "+data.Code,()=>{StopPlayback();search=data.Code+" ";Render(2);});
        ActionBtn(after,State.Stage=="intro"?"开始诊断":State.Stage=="map"?"返回学习地图":"回到引导学习",()=>Render(0));
        if(State.Stage=="map" && !State.Ready && State.Map[UnitIndex].Level<State.Target)
            ActionBtn(after,"练习本模块",()=>Pick(UnitIndex));
        if(Scene==3)ActionBtn(after,"从头看",()=>{Progress.Path[Module]=0;Seek(0);});
        Txt(media,Scene==3?"试试另一种选择，对照结果。图解自测不计入独立评级。":"←  →  切换场景     ·     播放到判断题时自动暂停",12,Muted,false,2);
        FilterLessons();
    }

    void QuickCheck(){
        StopPlayback();View=5;Body.Children.Clear();Get<ScrollViewer>("Scroll").ScrollToTop();
        var q=LessonNow.Quiz;
        Header("图解课堂    /    "+LessonNow.Name,"换一个情境，再试一次");
        var p=Paper();Txt(p,q.Question,18,Ink,true);
        Txt(p,"写下数值或题中选项。只记录随堂自测，不影响独立等级。",13,Dim,false,12);
        var answer=Input(p,"",52,s=>{});
        var result=Txt(p,"",14,Green,true,10);var row=Row(p);
        int misses=0;
        Action send=()=>{
            if(!answer.IsEnabled || string.IsNullOrWhiteSpace(answer.Text))return;
            if(!q.Accept(answer.Text)){
                result.Foreground=Brush("#99471F");
                result.Text=++misses==1?q.Probe:"解法："+q.Why+"  请再试一次。";
                answer.SelectAll();answer.Focus();return;
            }
            answer.IsEnabled=false; Progress.Solved[Module]=true; Save();FilterLessons();
            result.Foreground=Brush(Green);
            result.Text="答对了。"+q.Why;
            row.Children.Clear();
            var remaining=Route.Skip(Ordinal+1).Concat(Route.Take(Ordinal)).Where(i=>!Progress.Solved[i]).ToList();
            if(remaining.Count>0){
                int next=remaining[0];
                ActionBtn(row,"下一课 → "+Lesson.All[next].Topic,()=>OpenLesson(next),true);
            }else{
                result.Text+="\n本模块自测已完成。接下来试试不看图解，独立作答。";
                if(State.Stage=="map" && State.Map[UnitIndex].Level<State.Target)
                    ActionBtn(row,"练习本模块",()=>Pick(UnitIndex),true);
                else ActionBtn(row,State.Stage=="intro"?"去做起点诊断":"返回引导学习",()=>Render(),true);
                int next=Enumerable.Range(1,7).Select(i=>(UnitIndex+i)%8)
                    .Where(u=>Lesson.Routes[u].Any(k=>!Progress.Solved[k])).DefaultIfEmpty(-1).First();
                if(next>=0)ActionBtn(row,"下一模块 → "+Book.Units[next].Name,()=>OpenLesson(FirstOpen(next)));
            }
            if(remaining.Count>0 && State.Stage=="learn")ActionBtn(row,"回到引导学习",()=>Render());
            ActionBtn(row,"回看本课",()=>Render(4));
            ActionBtn(row,"面试追问 "+LessonNow.Code,()=>{search=LessonNow.Code+" ";Render(2);});
        };
        ActionBtn(row,"核对答案",send,true);
        ActionBtn(row,"回看本课",()=>Render(4));
        answer.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;send();}};
        answer.Focus();
    }
}
}
