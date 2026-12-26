using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace WenZhi {
public sealed class InterviewProfile {
    public string Source, Evidence, Opening;
    public int LessonId;
    public static InterviewProfile[] Read(string file){
        var rows=new InterviewProfile[8];
        if(file==null || !File.Exists(file))return rows;
        try{
            if(new FileInfo(file).Length>32000)throw new InvalidDataException();
            foreach(string line in File.ReadAllLines(file,Encoding.UTF8)){
                if(string.IsNullOrWhiteSpace(line))continue;
                var a=line.Split('|');
                if(a.Length!=5 || !int.TryParse(a[0],out int unit) || unit<0 || unit>=8 ||
                    rows[unit]!=null || a.Any(s=>string.IsNullOrWhiteSpace(s) || s.Length>320))throw new InvalidDataException();
                int id=Array.FindIndex(Lesson.All,l=>l.Unit==unit && l.Topic==a[1]);
                if(id<0)throw new InvalidDataException();
                rows[unit]=new InterviewProfile{Source=a[2],Evidence=a[3],Opening=a[4],LessonId=id};
            }
            return rows;
        }catch(IOException){return new InterviewProfile[8];}
        catch(InvalidDataException){return new InterviewProfile[8];}
        catch(UnauthorizedAccessException){return new InterviewProfile[8];}
    }
}
public sealed class InterviewTurn {
    public string Answer;
    public Advice Feedback;
}
public sealed class InterviewSession {
    public int LessonId;
    public string Code="",Opening="",Draft="";
    public InterviewTurn[] Turns=new InterviewTurn[0];
    public bool Complete=>Turns.Length>=5 || (Turns.Length>=3 && Last.status=="correct")
        || (Turns.Length>=4 && Last.Final);
    public Advice Last=>Turns.LastOrDefault()?.Feedback;
    public string Question=>Last?.follow??Opening;
    public bool Started=>Draft.Length>0 || Turns.Length>0;
    public bool Valid(int unit)=>LessonId>=0 && LessonId<Lesson.All.Length && Lesson.All[LessonId].Unit==unit &&
        Opening!=null && Opening.Length>0 && Opening.Length<=1800 && Draft!=null && Draft.Length<=900 &&
        Code!=null && (Code=="" || Book.Bank.Any(q=>q.StartsWith(Code+" "))) && Turns!=null && Turns.Length<=5 &&
        Turns.All(t=>t!=null && !string.IsNullOrWhiteSpace(t.Answer) && t.Answer.Length<=900 && t.Feedback!=null && t.Feedback.ValidFor(unit));
}
public sealed class ReviewPoint {
    public long Due;
    public int Topic;
    public string Task="",Code="",Reason="";
    public Attempt[] Attempts=new Attempt[0];
    public string Status=>Attempts.Last().status;
    public bool Recheck=>Status=="correct" && Attempts.Last().helped;
    public bool Valid()=>Topic>=0 && Topic<Lesson.All.Length && Task!=null && Task.Length<=840 && Reason!=null && Reason.Length<=840 &&
        Code!=null && (Code=="" || Book.Bank.Any(q=>q.StartsWith(Code+" "))) &&
        Due>0 && Due<DateTime.MaxValue.Ticks && Attempts!=null && Attempts.Length>0 &&
        Attempts.Length<=5 && Attempts.All(a=>a!=null && a.Valid());
}
public sealed class Interviews {
    public bool Open;
    public int Unit=6;
    public InterviewSession[] Sessions=new InterviewSession[8];
    public ReviewPoint[] Points=new ReviewPoint[0];
    public bool Valid()=>Unit>=0 && Unit<8 && Sessions?.Length==8 &&
        Sessions.Select((s,i)=>s==null || s.Valid(i)).All(x=>x) && Points!=null && Points.Length<=Lesson.All.Length+Book.Bank.Count &&
        Points.All(p=>p!=null && p.Valid()) && Points.Select(p=>p.Topic+":"+p.Code).Distinct().Count()==Points.Length &&
        Sessions.All(s=>s==null || !s.Complete || !s.Last.Final || Point(s.LessonId,s.Code)!=null);
    public ReviewPoint Point(int id,string code="")=>Points.FirstOrDefault(p=>p.Topic==id && p.Code==code);
    public void Record(InterviewSession session,Advice feedback,DateTimeOffset now){
        int id=session.LessonId;
        if(Sessions[Lesson.All[id].Unit]!=session || session.Complete || string.IsNullOrWhiteSpace(session.Draft)
            || !feedback.ValidFor(Lesson.All[id].Unit))throw new InvalidDataException();
        session.Turns=session.Turns.Concat(new[]{new InterviewTurn{Answer=session.Draft,Feedback=feedback}}).ToArray();
        session.Draft="";
        // A whole interview is one attempt, never one per follow-up.
        if(!session.Complete || !feedback.Final)return;
        var p=Point(id,session.Code);
        if(p==null){p=new ReviewPoint{Topic=id,Code=session.Code};Points=Points.Concat(new[]{p}).ToArray();}
        p.Reason=feedback.correction;p.Task=feedback.exercise;
        int hours=feedback.hours;
        bool coached=session.Turns.Take(session.Turns.Length-1).Any(t=>t.Feedback.status!="correct");
        if(coached)hours=Math.Min(hours,24);
        p.Due=now.AddHours(hours).UtcTicks;
        p.Attempts=p.Attempts.Concat(new[]{new Attempt{status=feedback.status,at=now.ToUnixTimeSeconds(),helped=coached}})
            .Reverse().Take(5).Reverse().ToArray();
    }
    public IEnumerable<ReviewPoint> Queue(long now)=>Points.OrderBy(p=>p.Due<=now?0:1)
        .ThenBy(p=>p.Status=="incorrect"?0:p.Status=="partial"?1:p.Recheck?2:3).ThenBy(p=>p.Due);
    public static int MapBank(string code){
        int n=int.Parse(code.Substring(code.StartsWith("FDE-Q")?5:1));
        int unit=code.StartsWith("FDE-Q")?
            (n>=13 && n<=24?0:n>=41 && n<=60?4:n>=75 && n<=144?6:n>=145 && n<=184?5:7):
            "RVMECSG".IndexOf(code[0]);
        if(unit<0)unit=0; // Behavioral questions use the project module.
        // Use an explicit cross-module link when the atlas already supplies one.
        var linked=Enumerable.Range(0,Lesson.All.Length).Where(i=>Lesson.All[i].Code==code)
            .OrderBy(i=>Lesson.All[i].Unit==unit?0:1).ToArray();
        if(linked.Length>0)return linked[0];
        switch(code){
            case "C1":case "V1":return Array.FindIndex(Lesson.All,l=>l.Topic=="卷积与步长");
            case "C3":case "V3":return Array.FindIndex(Lesson.All,l=>l.Topic=="掩码重叠");
            case "G3":return Array.FindIndex(Lesson.All,l=>l.Topic=="KV 缓存");
            case "G4":return Array.FindIndex(Lesson.All,l=>l.Topic=="因果注意力");
            case "G5":case "G6":return Array.FindIndex(Lesson.All,l=>l.Topic=="检索还是生成");
            case "FDE-Q041":case "FDE-Q066":return Array.FindIndex(Lesson.All,l=>l.Topic=="超时与回查");
            case "FDE-Q042":case "FDE-Q056":return Array.FindIndex(Lesson.All,l=>l.Topic=="并发争抢");
            case "FDE-Q063":case "FDE-Q075":return Array.FindIndex(Lesson.All,l=>l.Topic=="检索与撤权");
        }
        var defaults=new[]{"个人贡献","配对盲评","隔离验证集","逐层对拍","缓存有效性","代理信号","工作流与自主性","需求访谈"};
        var topic=defaults[unit];
        if(code.StartsWith("FDE-Q")){
            if(n>=75 && n<=92)topic="检索还是生成";
            if(n>=111 && n<=126)topic="任务验收";
            if(n>=127 && n<=144)topic="工具确认";
            if(n>=163 && n<=172){unit=7;topic="数据出域";}
            if(n>=173 && n<=184)topic="日志完整性";
            if(n>=185 && n<=196)topic="试点净收益";
            if(n>=197 && n<=204)topic="运营交接";
        }
        return Lesson.Routes[unit].Single(i=>Lesson.All[i].Topic==topic);
    }
}

public sealed partial class Tutor {
    internal InterviewProfile[] profiles;
    Interviews PanelState=>State.Mock;
    static string BankPrompt(string code)=>Book.Bank.Single(q=>q.StartsWith(code+" ")).Split(new[]{"   "},2,StringSplitOptions.None).Last();
    static readonly string[] Seeds={"个人贡献","遮挡与跟踪","抽样盲区","逐层对拍","缓存有效性","整包回滚","超时与回查","需求访谈"};
    // Narrow checks only for the corresponding profile topic. Do not apply these to arbitrary bank questions.
    static readonly string[] EvidenceChecks={
        "周期变化需要同口径起止点、样本和对照。团队整体改善不等于个人贡献，须隔离个人改动或说明归因限制。",
        "遮挡时光流可能跟到背景。讨论跟踪失效如何抑制错误提示、如何重捕获；平均检测精度不能代替误提示和恢复指标。",
        "只抽低置信会漏掉高置信错误。分层随机抽检、独立盲标，按真实分布加权或分层报告；在独立设备样本复验。",
        "只看最终成片不能归因量化。同一输入分段对照预处理、浮点、量化与设备输出，固定中间结果隔离渲染。",
        "文件名不能代表内容。键需覆盖输入、模型、预处理和配置版本，验证相同输入命中、变更后失效，结果对照无缓存基线。",
        "先停止扩量；恢复兼容的模型、渲染和配置组合；按受影响机型和旧版基线验证，大盘均值不能证明局部恢复。",
        "超时不是未执行的证据。原键回查下游，防止并发重复执行；无法确认状态或幂等时停止自动重试并对账。",
        "先还原用户流程和失败样例，再约定对照基线、验收与停止条件。展示或模型规模不能替代可量化的业务改善。"
    };
    static readonly string[] Standards={
        "区分团队成果和个人行动，说明可复核的证据、对照与局限。",
        "解释视觉机制、失败样例、可对照的指标与验收。",
        "明确样本独立性、分母、偏差来源和验证方法。",
        "分清输入、转换、运行时边界，说明如何定位和验证差异。",
        "说明算法或代码的关键步骤、正确性、代价和边界测试。",
        "说明关键指标、故障定位、恢复路径和验证信号。",
        "解释模型或工具行为、约束、失败模式及可复现的检验。",
        "说明业务决策、约束、可衡量的成果和责任边界。"
    };
    ReviewPoint PriorityReview(int unit){
        long now=DateTime.UtcNow.Ticks;
        return PanelState.Queue(now).FirstOrDefault(p=>Lesson.All[p.Topic].Unit==unit && (p.Due<=now || p.Status!="correct"));
    }
    int Suggested(int unit){
        var review=PriorityReview(unit);
        if(review!=null)return review.Topic;
        int weak=Lesson.ReviewLesson(unit,State.Map[unit].Weak);
        if(weak>=0 && PanelState.Point(weak)==null)return weak;
        var focus=Chapter.All.FirstOrDefault(c=>c.Link.Unit==unit && Guide.Entries[c.Id].Finished && !Guide.Entries[c.Id].Solid && PanelState.Point(c.LessonId)==null);
        if(focus!=null)return focus.LessonId;
        var session=PanelState.Sessions[unit];
        if(session!=null && session.Complete && session.Last.status=="correct"){
            int target=Lesson.Routes[unit].First(i=>Lesson.All[i].Topic==session.Last.target);
            if(target!=session.LessonId && PanelState.Point(target)==null)return target;
        }
        int seed=profiles[unit]?.LessonId??Array.FindIndex(Lesson.All,l=>l.Topic==Seeds[unit]);
        return PanelState.Point(seed)==null?seed:Lesson.Routes[unit].OrderBy(id=>PanelState.Point(id)?.Due??0).ThenBy(id=>Progress.Solved[id]).First();
    }
    InterviewSession NewMock(int id,string code=""){
        var l=Lesson.All[id];var card=profiles[l.Unit];
        var old=PanelState.Point(id,code);
        string opening=code!=""?BankPrompt(code):card?.LessonId==id?card.Opening:
            l.Title+" 请用一个具体例子解释原理，再说明你会怎样验证。";
        var previous=PanelState.Sessions[l.Unit];
        if(previous!=null && previous.Complete && !previous.Last.Final && previous.LessonId==id && previous.Code==code)
            opening+="\n上次待澄清："+previous.Last.follow;
        else if(old!=null)opening+="\n上次留题："+old.Task;
        return new InterviewSession{LessonId=id,Code=code,Opening=opening};
    }
    void OpenMock(int id,string code="",bool restart=false){
        if(Locked)return;
        int unit=Lesson.All[id].Unit;
        var old=PanelState.Sessions[unit];
        if(old==null || restart || old.LessonId!=id || old.Code!=code){
            if(old!=null && old.Started && !old.Complete &&
                MessageBox.Show(Win,"当前模块有未完成的模拟面试。换题会替换这场问答，确认继续？","保留当前练习",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            PanelState.Sessions[unit]=NewMock(id,code);
        }
        PanelState.Unit=unit;Render(7);Save();
    }
    void ResumeMock(int unit){PanelState.Unit=unit;Render(7);Save();}
    void ShowInterview(){
        int unit=PanelState.Unit;
        var m=PanelState.Sessions[unit]??(PanelState.Sessions[unit]=NewMock(Suggested(unit),PriorityReview(unit)?.Code??""));
        var l=Lesson.All[m.LessonId];var card=profiles[unit];
        Txt(Skills,"模拟面试   /   八个模块",12,"#BCD6CC",true);
        for(int i=0;i<8;i++){
            int k=i;
            var active=PanelState.Sessions[k];
            string mark=active==null?"":active.Complete?"复盘":active.Turns.Length+" 轮";
            MenuRow(Book.Units[k].Name,mark,unit==k,false,()=>ResumeMock(k));
        }
        if(card!=null)MenuRow("本模块履历题",Lesson.All[card.LessonId].Topic,false,true,
            ()=>OpenMock(card.LessonId,"",m.Complete || !m.Opening.StartsWith(card.Opening)));
        var plan=MenuRow("学习与练习计划",PanelState.Points.Count(p=>p.Due<=DateTime.UtcNow.Ticks)+" 到期",false,true,ShowPlan);
        plan.Margin=new Thickness(0,14,0,0);
        Txt(Skills,"每场 3–5 轮，按模块续答。\n评估不计入独立等级。",12,"#BCD6CC",false,10);
        Header(Book.Units[unit].Name+"    /    "+(m.Code==""?l.Topic:m.Code)+"    ·    DeepTutor",
            m.Complete?"面试复盘":new[]{"开场陈述","追问细节","检验判断","补足证据","最后澄清"}[m.Turns.Length]+"   /   第 "+(m.Turns.Length+1)+" 轮");
        if(!m.Complete && card!=null){
            var context=Paper(14,"#E8F2EB");
            Txt(context,"本机资料   ·   "+card.Source,12,Green,true);
            Txt(context,card.Evidence,14,Ink,false,4);
        }else if(card==null)Txt(Body,"通用题面 · 未加载本机履历，可按假设案例回答。",13,Dim,false,6);
        if(!m.Complete){
            var p=Paper(17);
            if(m.Last!=null){
                Txt(p,m.Last.Label+"   ·   "+m.Last.correction,14,Blue,true);
                Txt(p,m.Last.status=="correct"?"换个条件验证":"本轮追问",12,Green,true,10);
            }
            Txt(p,m.Question,17,Ink,true,6);
            var field=Input(p,m.Draft,100,s=>{m.Draft=s;ScheduleSave();});field.MaxLength=900;
            System.Windows.Automation.AutomationProperties.SetName(field,"面试作答");
            var row=Row(p,10);
            var status=Txt(p,MentorClient.Installed?"Ctrl + Enter 提交。请区分个人实做、团队贡献和拟议方案。":"未安装 DeepTutor，先运行 setup-mentor.ps1。仍可写草稿。",13,Dim,false,4);
            var send=ActionBtn(row,"提交给 DeepTutor",()=>{},true);
            var cancel=ActionBtn(row,"取消生成",CancelMentor);cancel.Visibility=Visibility.Collapsed;
            Action enable=()=>send.IsEnabled=MentorClient.Installed && pending==null && !string.IsNullOrWhiteSpace(m.Draft);
            field.TextChanged+=(s,e)=>enable();enable();
            field.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && send.IsEnabled){
                    e.Handled=true;send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
            send.Click+=async(s,e)=>{
                if(!send.IsEnabled || pending!=null)return;
                field.IsEnabled=send.IsEnabled=false;cancel.Visibility=Visibility.Visible;
                var watch=System.Diagnostics.Stopwatch.StartNew();
                var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
                Action update=()=>status.Text="本机评估中 · "+(int)watch.Elapsed.TotalSeconds+" 秒。取消或切页会保留草稿，不计分。";
                tick.Tick+=(sender,args)=>update();
                update();tick.Start();
                string error;
                try{error=await AnswerMock(m);}finally{tick.Stop();}
                if(error==null)return;
                status.Text=error;field.IsEnabled=true;cancel.Visibility=Visibility.Collapsed;enable();
            };
            field.Focus();
        }else FinishPanel(m);
        if(m.Turns.Length>0){
            var tape=new StackPanel();
            Body.Children.Add(new Expander{Header="逐轮复盘   ·   "+m.Turns.Length+" 条回答",Content=tape,
                IsExpanded=m.Complete,Margin=new Thickness(0,16,0,0)});
            for(int i=0;i<m.Turns.Length;i++){
                var turn=m.Turns[i];
                Txt(tape,(i+1)+"   "+(i==0?m.Opening:m.Turns[i-1].Feedback.follow),15,Ink,true,12);
                Txt(tape,turn.Answer,14,Dim,false,6);
                Txt(tape,turn.Feedback.Label+" · "+turn.Feedback.correction,14,Blue,false,6);
            }
        }
    }
    internal object MockPayload(InterviewSession m){
        int id=m.LessonId;
        var l=Lesson.All[id];int u=l.Unit;
        bool personalized=m.Code=="" && profiles[u]?.LessonId==id && m.Opening.StartsWith(profiles[u].Opening);
        string rubric=personalized?"以实际面试问题为准。区分亲历与拟议设计，不因没做过假设项目扣分。不要求猜测未给出的数据或教材案例。":
            m.Code==""?l.Frames[3][5]+" "+l.Frames[3][2+l.Right*2]:
            "按原题实际考查内容评估，不要求回答无关概念。若为动机或个人选择题，只评估论证与证据，不判断个人偏好对错。";
        return new{
            question=m.Opening,story=m.Draft,topic=l.Topic,profile=profiles[u]?.Evidence??"",
            panel=m.Turns.Select((t,i)=>new{question=i==0?m.Opening:m.Turns[i-1].Feedback.follow,answer=t.Answer}).ToArray(),
            current=m.Question,round=m.Turns.Length+1,
            rubric=Standards[u]+" "+rubric+(personalized && l.Topic==Seeds[u]?" 核心判断："+EvidenceChecks[u]:""),
            topics=Lesson.Routes[u].Select(x=>Lesson.All[x].Topic).ToArray(),
            history=PanelState.Point(id,m.Code)?.Attempts,helped=m.Turns.Any(x=>x.Feedback.status!="correct")
        };
    }
    async Task<string> AnswerMock(InterviewSession m){
        idle.Stop();
        using(var source=new CancellationTokenSource()){
            pending=source;
            try{
                var response=await mentor.Request(MockPayload(m),source.Token,PanelState.Unit);
                if(pending!=source || View!=7 || PanelState.Sessions[PanelState.Unit]!=m)return "已取消";
                pending=null;idle.Start();
                PanelState.Record(m,response,DateTimeOffset.UtcNow);
                Render(7);Save();
                return null;
            }catch(Exception ex){
                if(pending!=source)return "已取消，本轮未计分。";
                pending=null;mentor.Dispose();
                return (ex is TimeoutException?"等待模型超时。":"没有取得有效反馈，请检查模型与显存。")+" 草稿已保留，可以重试。";
            }
        }
    }
    void FinishPanel(InterviewSession m){
        var l=Lesson.All[m.LessonId];var a=m.Last;
        var p=Paper(18,"#E8F2EB");
        Txt(p,a.Label+"   ·   "+(a.Final?"复习 "+new DateTime(PanelState.Point(m.LessonId,m.Code).Due,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm"):"不更新原计划"),15,Green,true);
        Txt(p,a.correction,16,Ink,true,8);
        if(a.Final && PanelState.Point(m.LessonId,m.Code).Recheck)
            Txt(p,"经追问后通过。24 小时内再独立答一次，确认脱离提示也能解释。",14,Green,true,8);
        Txt(p,a.Final?"下一次要做   ·   "+a.exercise:"下次先澄清   ·   "+a.follow,14,Ink,false,8);
        int next=Lesson.Routes[l.Unit].First(id=>Lesson.All[id].Topic==a.target);
        var row=Row(p,12);
        ActionBtn(row,"查看学习计划",ShowPlan,true);
        ActionBtn(row,"补课 · "+l.Topic,()=>OpenLesson(m.LessonId));
        ActionBtn(row,"重新面试",()=>OpenMock(m.LessonId,m.Code,true));
        if(next!=m.LessonId)ActionBtn(row,"延伸 · "+a.target,()=>OpenMock(next));
    }
    void ShowPlan(){
        CancelMentor();Body.Children.Clear();Get<ScrollViewer>("Scroll").ScrollToTop();
        Header("模拟面试   /   按证据排序","学习与练习计划");
        Txt(Body,"到期优先，再看待纠正和待补充的题。模块推荐还会参考诊断错题、家教手记和图解进度。",13,Dim,false,6);
        var now=DateTime.UtcNow.Ticks;
        var priority=PanelState.Queue(now).FirstOrDefault(p=>p.Due<=now || p.Status!="correct");
        if(priority!=null){
            var first=Paper(16,"#E8F2EB");
            var l=Lesson.All[priority.Topic];
            Txt(first,"先练这一题   /   "+Book.Units[l.Unit].Name+" · "+l.Topic+"  "+priority.Code+"   ·   "+
                (priority.Due<=now?"已到期":new DateTime(priority.Due,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm")),16,Green,true);
            Txt(first,priority.Reason,14,Ink,false,6);
            Txt(first,"验收任务   ·   "+priority.Task,15,Ink,true,8);
            var actions=Row(first,10);
            ActionBtn(actions,"先学 · "+l.Topic,()=>OpenLesson(priority.Topic));
            ActionBtn(actions,"带着作业复练",()=>OpenMock(priority.Topic,priority.Code,true),true);
        }
        Txt(Body,"各模块下一场",14,Green,true,14);
        var next=Row(Body,12);
        foreach(var k in new[]{6,7,0,1,2,3,4,5}){
            int id=Suggested(k);
            var session=PanelState.Sessions[k];
            bool resume=session!=null && session.Started && !session.Complete;
            bool clarify=session!=null && session.Complete && !session.Last.Final;
            var code=PriorityReview(k)?.Code??"";
            var b=ActionBtn(next,Book.Units[k].Name+" · "+(resume?"续答":clarify?"继续澄清":code!=""?code:Lesson.All[id].Topic),()=>{
                if(resume)ResumeMock(k);
                else if(clarify)OpenMock(session.LessonId,session.Code,true);
                else OpenMock(id,code,true);
            });
            b.ToolTip="综合最近错题、自评薄弱点和已完成的图解推荐";
        }
        foreach(var item in PanelState.Queue(now)){
            if(item==priority)continue;
            var l=Lesson.All[item.Topic];
            var p=Paper(15);
            string grade=item.Recheck?"追问后通过 · 独立复验":item.Status=="correct"?"巩固":item.Status=="partial"?"待补充":"需纠正";
            Txt(p,Book.Units[l.Unit].Name+" / "+(item.Code==""?l.Topic:item.Code)+"   ·   "+grade+"   ·   "+
                (item.Due<=now?"已到期":new DateTime(item.Due,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm")),14,Green,true);
            Txt(p,item.Reason,14,Dim,false,6);
            Txt(p,item.Task,15,Ink,false,6);
            var r=Row(p,9);
            ActionBtn(r,"回看图解 · "+l.Topic,()=>OpenLesson(item.Topic));
            ActionBtn(r,"带着作业复练",()=>OpenMock(item.Topic,item.Code,true),item.Due<=now);
        }
        if(PanelState.Points.Length==0)Txt(Body,"完成一场有明确评估的模拟面试后，这里会显示补练任务和复习日期。",14,Dim,false,16);
    }
}
}
