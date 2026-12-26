using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Linq;

namespace WenZhi {
static class Checks {
    static void Draw(Tutor t, string dir, string name) {
        if(string.IsNullOrEmpty(dir))return;
        var w=t.Win; var g=(FrameworkElement)w.Content;
        g.Measure(new Size(w.Width,w.Height));
        g.Arrange(new Rect(0,0,w.Width,w.Height));
        g.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);
        bmp.Render(g);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(dir,"tutor-"+name+".png")))png.Save(f);
    }
    static void Right(Course c) { c.Submit(c.Current.Answer.Split('/')[0]); }
    static void Check(bool pass) {if(!pass)throw new Exception("assertion failed");}
    static Button Find(DependencyObject root,string name,bool exact=false) {
        if(root is Button b && (exact?b.Content.ToString()==name:b.Content.ToString().StartsWith(name)))return b;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) {
            var item=Find(child,name,exact); if(item!=null)return item;
        }
        return null;
    }
    static void Click(Tutor t,string name) {
        var b=Find(t.Body,name,true)??Find(t.Body,name);
        if(b==null)throw new Exception("Missing control "+name);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static async System.Threading.Tasks.Task Audit(Tutor t,string dir,string report){
        var state=t.State;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        File.WriteAllText(report,"Local only: generated feedback may reflect profile details.\n");
        for(int round=1;round<=5;round++){
            for(int unit=0;unit<8;unit++){
                if(state.Mock.Sessions[unit]?.Complete==true)continue;
                state.Mock.Unit=unit;t.Render(7);
                var m=state.Mock.Sessions[unit];
                Check(m.Opening==t.profiles[unit].Opening && m.Turns.Length==round-1);
                string key=unit+"-"+round;
                string file=Path.Combine(dir,key+".txt");
                for(int i=0;i<600 && !File.Exists(file);i++)await System.Threading.Tasks.Task.Delay(500);
                var answer=File.ReadAllText(file).Trim();
                Check(answer.Length>0 && answer.Length<=900);
                FindBox(t.Body).Text=answer;
                Click(t,"提交给 DeepTutor");
                while(t.Waiting)await System.Threading.Tasks.Task.Delay(100);
                Check(m.Turns.Length==round && m.Draft=="" && m.Last.ValidFor(unit));
                var saved=Course.Decode(state.Encode()).Mock;
                var p=saved.Point(m.LessonId);
                var a=m.Last;
                var action=m.Complete && a.Final?"作业 "+a.exercise:"追问 "+a.follow;
                File.AppendAllText(report,key+" "+timer.ElapsedMilliseconds+" "+a.status+" "+a.correction+" | "+action+
                    " | "+a.target+" "+(p==null?"-":Math.Round((p.Due-DateTime.UtcNow.Ticks)/(double)TimeSpan.TicksPerHour)+"h")+"\n");
                if(!m.Complete || !a.Final){Check(p==null);continue;}
                Check(p!=null && p.Attempts.Length==1 && p.Task==a.exercise && p.Status==a.status && p.Due>DateTime.UtcNow.Ticks);
                if(p.Recheck)Check(p.Due<=DateTime.UtcNow.AddHours(24).Ticks);
                Click(t,"查看学习计划");
                Check(Find(t.Body,"带着作业复练")!=null);
                var replay=new Tutor(Course.Decode(state.Encode()),null);
                try{
                    Click(replay,"重新面试");
                    var retry=replay.State.Mock.Sessions[unit];
                    Check(retry.LessonId==m.LessonId && retry.Opening.Contains(p.Task) && retry.Turns.Length==0);
                }finally{replay.EndTest();}
            }
        }
        Check(state.Mock.Sessions.All(s=>s.Complete) && state.Total==0);
        File.AppendAllText(report,"DONE: "+state.Mock.Points.Length+" graded.\n");
    }
    public static int Live(Application app,string dir,bool mock=false,bool profiles=false,bool audit=false){
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        app.Dispatcher.InvokeAsync(async ()=>{
            int code=1;
            Tutor t=null;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            string report=Path.Combine(dir,audit?"audit.log":profiles?"tutor-modules.log":mock?"tutor-interview.log":"tutor-mentor.log");
            if(audit && !Directory.Exists(dir)){app.Shutdown(2);return;}
            try{
                var state=new Course();
                if(profiles){
                    t=new Tutor(state,null);
                    t.profiles=InterviewProfile.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"private","interview-profile.txt"));
                    Check(t.profiles.All(p=>p!=null));
                    if(audit){await Audit(t,dir,report);code=0;return;}
                    File.WriteAllText(report,"Module,ms,status\n");
                    string[] samples={
                        "我会对照变更前后同等规模的任务，记录每一阶段起止时间。团队结果不能全部归功于个人。",
                        "对比遮挡前后的框和光流残差，跟踪失效后重新检测，用身份切换次数检验。",
                        "按置信度和场景分层抽样盲审，对照人工标注计算各层误差，按真实流量加权。",
                        "先固定输入，逐层导出浮点图、转换图和量化图的输出，检查首处超出误差阈值的算子，并单独比较渲染。",
                        "缓存键包含模型、输入、预处理和配置的哈希，验证更换权重后不命中。",
                        "先暂停灰度，按机型回滚整个版本，对照原版本观察失败率与耗时。",
                        "假设是我的方案，我会使用原请求键回查任务状态，无法去重也无法回查时停止重试并人工对账。",
                        "拟议试点：先让一线人员展示一次失败，用同一批样例对照人工基线，事先约定返工率上限和停止条件。"};
                    foreach(int u in new[]{7,6,0,1,2,3,4,5}){
                        state.Mock.Unit=u;t.Render(7);
                        var m=state.Mock.Sessions[u];
                        Check(m.Opening==t.profiles[u].Opening);
                        FindBox(t.Body).Text=samples[u];Click(t,"提交给 DeepTutor");
                        while(t.Waiting)await System.Threading.Tasks.Task.Delay(100);
                        Check(m.Turns.Length==1 && m.Question!=m.Opening && state.Mock.Points.Length==0);
                        File.AppendAllText(report,u+","+timer.ElapsedMilliseconds+","+m.Last.status+"\n");
                    }
                    code=0;return;
                }
                if(mock){
                    t=new Tutor(state,null);
                    t.profiles[6]=new InterviewProfile{LessonId=Array.FindIndex(Lesson.All,l=>l.Topic=="超时与回查"),
                        Source="演练样本",Evidence="参与过离线训练任务联调，不假定有生产平台经验。",
                        Opening="如果训练任务已经提交但回执超时，你会怎样避免重复启动？"};
                    t.Render(7);
                    var m=state.Mock.Sessions[6];
                    File.WriteAllText(report,"Synthetic interview\n");
                    var answers=new[]{
                        "超时就意味着任务一定没启动，换新请求键直接重试三次。",
                        "我撤回刚才的判断。回执超时不等于未执行。我会按原幂等键回查状态，已启动就复用任务编号，查不到且下游不支持去重时挂起人工核对。",
                        "并发提交时，用唯一约束对同一租户、请求键原子占位，绑定参数摘要；同键不同参数拒绝。下游支持幂等时按原键回查或重放，否则停止重试并人工对账。用并发请求和回执丢失注入验证仅启动一个任务。",
                        "我会记录挂起状态、时间和原请求键，人工对照下游运行记录，确认未执行后才允许补偿。核对重复启动率及悬挂任务数。",
                        "这是拟议设计。在测试环境模拟下游已启动但响应丢失，第二次按原键查询必须返回同一个任务编号，执行次数始终为一。"};
                    for(int i=0;i<answers.Length && !m.Complete;i++){
                        FindBox(t.Body).Text=answers[i]; Click(t,"提交给 DeepTutor");
                        while(t.Waiting)await System.Threading.Tasks.Task.Delay(100);
                        Draw(t,dir,"panel-"+(i+1));
                        Check(m.Turns.Length==i+1);
                        File.AppendAllText(report,timer.ElapsedMilliseconds+" ms · "+m.Last.status+" · "+m.Last.correction+" · "+m.Last.follow+" · "+m.Last.exercise+"\n");
                    }
                    Check(m.Complete && Course.Decode(state.Encode()).Mock.Points.Single().Attempts.Length==1 && state.Total==0);
                    Click(t,"查看学习计划");Draw(t,dir,"panel-plan");
                    state.Mock.Unit=1;t.Render(7);
                    FindBox(t.Body).Text="取消后保留草稿"; Click(t,"提交给 DeepTutor");t.Render(1);
                    await System.Threading.Tasks.Task.Delay(400);
                    Check(!t.Waiting && state.Mock.Sessions[1].Draft=="取消后保留草稿" && state.Mock.Sessions[1].Turns.Length==0);
                    code=0;return;
                }
                var d=state.Coach.Entries[0];d.Step=3;
                t=new Tutor(state,null);
                FindBox(t.Body).Text="超时就意味着任务没启动，我会换新请求键直接重试三次。";
                Click(t,"DeepTutor 动态追问");
                while(t.Waiting)await System.Threading.Tasks.Task.Delay(100);
                Draw(t,dir,"live-probe");
                Check(d.Step==4 && d.Probe!=null && d.Due==0 && d.History==null);
                File.WriteAllText(report,timer.ElapsedMilliseconds+" ms · "+d.Probe.status+" · "+d.Probe.follow+"\n");
                FindBox(t.Body).Text="我撤回前面的判断。超时不等于未执行。先按原幂等键回查；同一键绑定规范化参数摘要，并发请求通过数据库唯一约束原子占位。下游无法查单或去重时，停止自动重试并挂起人工对账。";
                Click(t,"DeepTutor 纠错并排课");
                while(t.Waiting)await System.Threading.Tasks.Task.Delay(100);
                Draw(t,dir,"live-plan");
                var saved=Course.Decode(state.Encode()).Coach.Entries[0];
                Check(saved.Finished && saved.History.Length==1 && saved.Due>DateTime.UtcNow.Ticks && state.Total==0);
                File.AppendAllText(report,timer.ElapsedMilliseconds+" ms · "+saved.Review.status+" · "+saved.Review.hours+" h · "+saved.Review.exercise+"\n");
                state.Coach.Index=1;state.Coach.Entries[1].Step=3;t.Render(6);
                FindBox(t.Body).Text="测试取消后保留的回答";
                Click(t,"DeepTutor 动态追问");t.Render(1);
                await System.Threading.Tasks.Task.Delay(400);
                Check(!t.Waiting && state.Coach.Entries[1].Probe==null && state.Coach.Entries[1].Story=="测试取消后保留的回答");
                code=0;
            }catch(Exception ex){
                File.AppendAllText(report,"FAIL: "+ex.GetType().Name+"\n");
            }finally{t?.EndTest();app.Shutdown(code);}
        });
        return app.Run();
    }
    static void PanelChecks(string dir){
        var state=Course.Decode(new Course{Mock=null}.Encode());
        var t=new Tutor(state,null);
        Check(t.profiles.All(p=>p==null) && Book.Bank.Count==320 && Lesson.All.Length==60);
        foreach(int id in Enumerable.Range(0,Lesson.All.Length)){
            t.OpenLesson(id);Click(t,"模拟面试");
            var m=state.Mock.Sessions[Lesson.All[id].Unit];
            Check(t.View==7 && m.LessonId==id && m.Valid(state.Mock.Unit) && t.MockPayload(m)!=null);
        }
        t.Render(2);
        var list=FindList(t.Body);
        var codes=Book.Bank.Select(q=>q.Split(' ')[0]).ToArray();
        Check(codes.Distinct().Count()==320 && list.Items.Count==320);
        var launch=Find(t.Body,"DeepTutor 模拟面试");
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        foreach(int n in Enumerable.Range(0,codes.Length)){
            list.SelectedIndex=n;
            int id=Interviews.MapBank(codes[n]);
            launch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var draft=state.Mock.Sessions[state.Mock.Unit];
            Check(draft.Code==codes[n] && draft.LessonId==id && Book.Bank[n].EndsWith(draft.Opening)
                && draft.Valid(Lesson.All[id].Unit) && t.MockPayload(draft)!=null);
            if(!string.IsNullOrEmpty(dir) && (n==0 || n==89 || n==319))
                File.WriteAllText(Path.Combine(dir,"tutor-bank-"+(n+1)+".log"),elapsed.ElapsedMilliseconds+" ms");
        }
        t.Render(2);list=FindList(t.Body);
        list.SelectedIndex=Array.IndexOf(codes,"FDE-Q025");Click(t,"DeepTutor 模拟面试");
        var mock=state.Mock;
        t.profiles[7]=new InterviewProfile{Source="练习资料",Evidence="小组试点",LessonId=mock.Sessions[7].LessonId,
            Opening="你如何还原一次试点？"};
        t.Render(7);
        t.Skills.Children.OfType<Button>().ElementAt(8).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(mock.Sessions[7].Opening==t.profiles[7].Opening && mock.Sessions[7].Code=="");
        t.Render(2);FindList(t.Body).SelectedIndex=Array.IndexOf(codes,"FDE-Q025");Click(t,"DeepTutor 模拟面试");
        var selected=mock.Sessions[7];
        Check(selected.Code=="FDE-Q025" && selected.Opening.Contains("企业知识"));
        FindBox(t.Body).Text="练习草稿";
        var reloaded=new Tutor(Course.Decode(state.Encode()),null);
        Check(reloaded.View==7 && FindBox(reloaded.Body).Text=="练习草稿");
        t.Win.Width=855;t.Win.Height=575;Draw(t,dir,"panel-small");
        var now=DateTimeOffset.UtcNow;
        for(int u=0;u<8;u++){
            var m=mock.Sessions[u];
            for(int i=0;!m.Complete && i<5;i++){
                string grade=u==1?"ungraded":u==7?"partial":u==3?"correct":i>0?"correct":u==2?"ungraded":"incorrect";
                m.Draft="作答 "+i;
                var a=new Advice{status=grade,correction="已提出方案，再验证失败路径。",follow="如何验证 "+i+"？",
                    target=Lesson.All[m.LessonId].Topic,exercise="对照两个候选流程的完成时间。",hours=grade=="ungraded"?0:u==7?12:72};
                mock.Record(m,a,now);
                if(!m.Complete)Check(mock.Point(m.LessonId,m.Code)==null && m.Question==a.follow);
            }
            Check(m.Complete && m.Turns.Length==(u==1?5:u==7?4:3));
        }
        Check(mock.Points.Length==7 && mock.Points.All(p=>p.Attempts.Length==1) && state.Total==0);
        Check(mock.Queue(now.UtcTicks).First().Code=="FDE-Q025");
        var independent=mock.Points.Single(p=>Lesson.All[p.Topic].Unit==3);
        Check(!independent.Recheck && independent.Due==now.AddHours(72).UtcTicks);
        Check(mock.Points.Count(p=>p.Recheck && p.Due==now.AddHours(24).UtcTicks)==5);
        Check(Course.Decode(state.Encode()).Mock.Valid());
        t.Win.Width=1140;t.Win.Height=800;t.Render(7);Click(t,"查看学习计划");Draw(t,dir,"panel-weak");
        Click(t,"带着作业复练");
        Check(mock.Sessions[7].Code=="FDE-Q025" && mock.Sessions[7].Opening.Contains("上次留题"));
        mock.Unit=1;t.Render(7);Click(t,"查看学习计划");
        int unresolved=mock.Sessions[1].LessonId;
        string pending=mock.Sessions[1].Last.follow;
        Click(t,Book.Units[1].Name+" · 继续澄清");
        Check(mock.Sessions[1].LessonId==unresolved && mock.Sessions[1].Opening.Contains(pending) && mock.Points.Length==7);
        Check(!mock.Sessions[0].Last.ValidFor(1));
        state.Begin();t.Render(7);Check(t.View==0);
        t.Render(2);Check(Find(t.Body,"DeepTutor 模拟面试")==null);
        mock.Sessions[7].LessonId=999;
        Check(!mock.Valid());
    }
    static void CoachChecks(string dir){
        var coached=new Course();
        var trial=coached.Coach.Entries[0];trial.Step=3;trial.Story="示例";
        var advice=new Advice{status="ungraded",target="任务验收",correction="需更多证据",follow="怎样验收？",exercise="核对任务记录"};
        var moment=DateTimeOffset.UtcNow;
        trial.Apply(advice,moment);
        Check(trial.Step==4 && trial.Follow(Chapter.All[0])==advice.follow);
        trial.Reply="核对终态";
        trial.Apply(advice,moment);
        Check(trial.Step==4 && trial.History==null && trial.Due==0);
        advice.status="partial";advice.hours=12;advice.mastery=50;
        trial.Apply(advice,moment);
        Check(trial.Finished && trial.History.Length==1 && trial.Due==moment.AddHours(12).UtcTicks);
        Check(coached.Coach.Recommend(coached,0,moment.UtcTicks)==3 && coached.Total==0);
        var roundTrip=Course.Decode(coached.Encode()).Coach.Entries[0];
        Check(roundTrip.Review.follow==advice.follow);
        roundTrip.Repeat();
        Check(roundTrip.Assignment==advice.exercise && roundTrip.Prompt(Chapter.All[0]).Contains(advice.exercise));
        Check(roundTrip.Probe==null && roundTrip.Review==null && roundTrip.History.Length==1);
        advice.target="未知";Check(!advice.Valid());
        advice.target="任务验收";advice.hours=-1;Check(!advice.Valid());
        advice.hours=12;advice.correction="";Check(!advice.Valid());
        var old=new Course{Coach=null};
        Check(!Course.Decode(old.Encode()).Coach.Open);
        var broken=new Course();broken.Coach.Entries[0].Step=80;
        bool rejected=false;
        try{Course.Decode(broken.Encode());}catch(InvalidDataException){rejected=true;}
        Check(rejected);
        var c=new Course();var t=new Tutor(c,null);
        Check(Chapter.All.Length==16 && Chapter.All.Select(x=>x.Link.Unit).Distinct().Count()==8 && t.View==6);
        c.Map[6].Weak=Book.Units[6].Items[6].Question;
        Check(c.Coach.Recommend(c,0,DateTime.UtcNow.Ticks)==2);
        c.Map[6].Weak="";
        var watch=System.Diagnostics.Stopwatch.StartNew();
        foreach(var ch in Chapter.All){
            int i=ch.Id;
            Check(new Uri(ch.Resource).Host=="github.com" && ch.Sample.Length>30);
            c.Coach.Index=i;t.Render(6);
            var d=c.Coach.Entries[i];
            foreach(var q in ch.Problems)Check(q.Accept(q.Answer.Split('/')[0]) && !q.Accept("???"));
            if(i%2==0){
                FindBox(t.Body).Text="?";Click(t,"核对答案");
                Check(d.Step==0 && d.Tries==1 && d.Assisted);
                Click(t,"看解法");Check(d.Tries==2);
            }
            FindBox(t.Body).Text=ch.Problems[0].Answer.Split('/')[0];Click(t,"核对答案");
            Check(d.Step==1);
            if(i==1){
                Draw(t,dir,"reading");Click(t,"看图解");
                Check(t.View==4 && c.Atlas.Module==ch.LessonId);
                t.Render(6);Check(d.Step==1);
            }
            Click(t,"合上讲义");Check(d.Step==2);
            if(i==2){Click(t,"重读讲义");Click(t,"合上讲义");Check(d.Step==2);}
            FindBox(t.Body).Text=ch.Problems[1].Answer.Split('/')[0];Click(t,"核对答案");
            Check(d.Step==3 && !Find(t.Body,"追问我的证据").IsEnabled);
            FindBox(t.Body).Text="示例：固定输入，先对照两条执行记录。";
            if(i==3){
                var reloaded=new Tutor(Course.Decode(c.Encode()),null);
                Check(reloaded.View==6 && FindBox(reloaded.Body).Text==d.Story);
                t.Win.Width=855;t.Win.Height=575;Draw(t,dir,"coach-small");
            }
            Click(t,i%2==0?"挑战方案边界":"追问我的证据");
            Check(d.Step==4 && d.Gap==(i%2==0?1:0));
            FindBox(t.Body).Text="示例：比较预期任务数和实际创建数量。";
            Click(t,i%2==0?"还需练习":"我已讲清");
            Check(d.Finished && d.Solid==(i%2==1) && d.Due>DateTime.UtcNow.Ticks && c.Total==0);
            if(i==0)Draw(t,dir,"debrief");
            if(!string.IsNullOrEmpty(dir) && (i==0 || i==7 || i==15))
                File.WriteAllText(Path.Combine(dir,"tutor-coach-"+(i+1)+".log"),watch.ElapsedMilliseconds+" ms");
        }
        var saved=Course.Decode(c.Encode());
        Check(saved.Coach.Entries.All(x=>x.Finished));
        var journal=t.Skills.Children.OfType<Button>().Last();
        journal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        FindBox(t.Body).Text="nonexistent";Check(Find(t.Body,"查看本章")==null);
        FindBox(t.Body).Text="撤权";Click(t,"查看本章");Check(c.Coach.Index==2);
        c.Coach.Entries[2].Due=DateTime.UtcNow.AddHours(-1).Ticks;
        Check(c.Coach.Recommend(c,0,DateTime.UtcNow.Ticks)==2);
        Click(t,"再练一次");var repeat=c.Coach.Entries[2];
        Check(repeat.Variant==1 && repeat.Step==0 && repeat.Previous.Length>0 && repeat.Story=="");
        long now=DateTime.UtcNow.Ticks;
        foreach(int days in new[]{1,3,7,7}){
            repeat.Step=4;repeat.Reply="reply";repeat.Finish(true,now);
            Check(repeat.Due==now+days*TimeSpan.TicksPerDay);
            repeat.Repeat();
        }
        repeat.Step=4;repeat.Reply="reply";repeat.Assisted=true;repeat.Finish(true,now);
        Check(repeat.Streak==0 && repeat.Due==now+TimeSpan.TicksPerDay);
        c.Begin();t.Render(6);Check(t.View==0);
    }
    public static int Run(string dir) {
        int step=1;
        try {
            var c=new Course();var t=new Tutor(c,null);
            step=2; Draw(t,dir,"coach");t.Render(4);Draw(t,dir,"atlas");
            t.Render();Draw(t,dir,"intro");
            Check(Book.Bank.Count==320);
            foreach(var unit in Book.Units) foreach(var x in unit.Items) {
                Check(x.Accept(x.Answer.Split('/')[0]) && !x.Accept("maybe"));
                if(x!=unit.Items.Last()) Check(x.Alternate!=null && x.Alternate.Accept(x.Alternate.Answer.Split('/')[0]));
            }
            step=3;
            c.Begin();for(int i=0;i<4;i++){ Check(c.Stage=="diagnostic"); Right(c); }
            Check(c.Stage=="map" && c.Total==0);
            c.Select(6); c.Submit("错误");t.Render();Draw(t,dir,"probe");
            Check(c.Tries==1 && c.Helped);
            c.Submit("错误"); Check(c.Helped && c.Alternate && c.Card==0);
            Check(Course.Decode(c.Encode()).Prompt==c.Prompt);
            Right(c);
            Check(c.Node.First==-1 && c.Node.Level==0);
            step=4;Right(c); Check(c.Node.First==1);
            c.Draft="sample";
            var saved=Course.Decode(c.Encode());Check(saved.Draft=="sample" && saved.Node.First==1);
            Right(c);Check(c.Node.Level==1);
            c.Node.Due=DateTime.UtcNow.AddMinutes(-1).Ticks; c.Select(6);Check(c.Review);
            c.Submit("unknown"); Check(c.Node.Level==0);
            step=5;c=new Course(); c.Target=5;c.Select(0);
            for(int i=0;i<8;i++){
                for(int j=0;j<8;j++)Right(c);
                Check(c.Teaching && c.Node.Level==3);
                c.Submit("defend"); c.Assess(true); Check(c.Node.Defended);
                Right(c);
                Check(c.Teaching && c.Node.Edge);
                c.Submit("independent teaching");Check(c.Stage=="rubric");c.Assess(true);
            }
            Check(c.Ready && c.Stage=="map");
            step=6;c.StartExam();c.Submit("wrong");Check(!c.Ready && c.Stage=="learn");
            Right(c);c.Submit("teach again");c.Assess(true);
            c.StartExam(); for(int j=0;j<9;j++)Right(c);
            Check(c.Stage=="done" && c.Total==100);
            step=7;t.State=c;t.Render();Draw(t,dir,"map");
            t.Render(2);t.Render(3);
            step=8;
            string temp=Path.Combine(Path.GetTempPath(),"WenZhi-test-"+Guid.NewGuid().ToString("N")+".json");
            try {
                var ui=new Tutor(new Course(),temp);
                ui.Render();
                Click(ui,"开始诊断");
                ui.Editor.Text="30%";Click(ui,"提交答案");
                Check(ui.State.Step==1 && ui.State.Map[0].Placement==1);
                for(int j=0;j<3;j++)Click(ui,"暂时不会");
                Check(ui.State.Stage=="map");
                Click(ui,"开始推荐模块");
                ui.Editor.Text="test draft";Check(ui.Save());
                var resumed=new Tutor(Course.Decode(File.ReadAllText(temp)),null);
                Check(resumed.Editor.Text=="test draft" && resumed.State.Prompt==ui.State.Prompt);
                Check(Course.Decode(File.ReadAllText(temp+".bak")).Stage=="learn");
                Click(resumed,"直接告诉我");
                Check(resumed.State.Alternate && resumed.State.Helped);
                resumed.Win.Width=870;resumed.Win.Height=590;Draw(resumed,dir,"small");
                var question=resumed.State.Prompt;
                Click(resumed,"看本题图解");
                Check(Lesson.ForCard(resumed.State.Focus,resumed.State.Card)==resumed.State.Atlas.Module);
                Click(resumed,"回到引导学习");Check(resumed.State.Prompt==question && resumed.State.Helped);
            } finally {
                foreach(var suffix in new[]{"",".bak",".tmp"}) File.Delete(temp+suffix);
            }
            step=9;
            c=new Course(); c.Select(0);Right(c);Right(c);
            c.Node.Due=DateTime.UtcNow.AddDays(-1).Ticks;c.Select(2);Right(c);Right(c);
            Check(c.Review && c.Focus==0);Right(c);Check(c.Focus==2 && !c.Review);
            c=new Course();c.Select(0);
            for(int i=0;i<8;i++) {
                for(int j=0;j<8;j++)Right(c);
                Check(c.Teaching && c.Node.Level==3);
                c.Submit("defend");c.Assess(true);
            }
            Check(c.Stage=="map" && c.Ready);
            c.StartExam(); for(int i=0;i<8;i++)Right(c);
            c.Submit("0");Check(c.Focus==6 && c.Node.Level==3 && !c.Ready);
            step=10;
            var a=new Course();a.Select(2);a.Draft="example";a.Map[0].Level=2;
            a.Atlas=null;
            var older=Course.Decode(a.Encode());
            Check(older.Draft=="example" && older.Total==5 && older.Atlas.Valid());
            older.Atlas.Scene[2]=999;
            older=Course.Decode(older.Encode());
            Check(older.Atlas.Valid() && older.Draft=="example");
            var u=new Tutor(older,null);
            Check(u.View==0 && u.Editor.Text=="example");
            var legacy=new Course();
            legacy.Atlas=new AtlasProgress{Module=3,Scene=new int[8],Path=new int[8],Solved=new bool[8]};
            legacy.Atlas.Scene[3]=3;legacy.Atlas.Path[3]=2;legacy.Atlas.Solved[3]=true;
            var migrated=Course.Decode(legacy.Encode()).Atlas;
            Check(migrated.Module==3 && migrated.Scene[3]==3 && migrated.Path[3]==2 && migrated.Solved[3] && migrated.Scene.Length==Lesson.All.Length);
            u.Render(4);Check(u.View==4 && Lesson.All.Length==60);
            Check(Lesson.Routes.SelectMany(r=>r).OrderBy(i=>i).SequenceEqual(Enumerable.Range(0,Lesson.All.Length)));
            for(int unit=0;unit<8;unit++){
                Check(Lesson.Routes[unit].Length>=6);
                for(int card=0;card<10;card++){
                    int id=Lesson.ForCard(unit,card);
                    var item=Book.Units[unit].Items[card];
                    Check(Lesson.All[id].Unit==unit && Lesson.ReviewLesson(unit,item.Question)==id);
                    if(item.Alternate!=null)Check(Lesson.ReviewLesson(unit,item.Alternate.Question)==id);
                }
            }
            var filter=FindBox(u.Skills);filter.Text="nothing-found";
            Check(u.Skills.Children.Count==3 && u.Skills.Children[2] is TextBlock);
            filter.Text="lru";Check(u.Skills.Children.Count>=3 && u.Skills.Children[2] is Button);
            filter.Clear();Check(u.Skills.Children.Count==10+Lesson.Routes[6].Length);
            Click(u,"自动播放");u.OpenLesson(3);u.AdvanceAuto();
            Check(older.Atlas.Scene[3]==0);u.OpenLesson(6);
            Click(u,"自动播放");u.AdvanceAuto();Check(older.Atlas.Scene[6]==1);
            u.AdvanceAuto();u.AdvanceAuto();Check(older.Atlas.Scene[6]==2);
            var reduce=Find(u.Body,"减少动态");if(reduce!=null)Click(u,"减少动态");
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var experiments=new bool[8];int sliders=0;
            for(int i=0;i<Lesson.All.Length;i++){
                step=20+i;
                var lesson=Lesson.All[i];
                Check(Book.Bank.Count(q=>q.StartsWith(lesson.Code+" "))==1 && (lesson.Right==0 || lesson.Right==1));
                u.OpenLesson(i);
                if(i==8){u.Win.Width=1260;u.Win.Height=845;}
                if(i==6)Click(u,"1  ");
                Check(u.LessonKey(Key.Right) && u.LessonKey(Key.Left));
                Click(u,"下一步");Click(u,"下一步");
                Check(older.Atlas.Scene[i]==2 && !u.LessonKey(Key.Right));
                foreach(int path in new[]{1-lesson.Right,lesson.Right}){
                    Click(u,lesson.Frames[2][4+path]);
                    Check(older.Atlas.Scene[i]==3 && older.Atlas.Path[i]==path+1);
                    var slider=FindControl<Slider>(u.Body);
                    if(slider!=null){
                        if(path==lesson.Right)sliders++;
                        experiments[lesson.Unit]=true;
                        var initial=slider.Value;slider.Value=slider.Minimum;slider.Value=slider.Maximum;
                        Click(u,"还原实验");Check(slider.Value==initial && older.Atlas.Path[i]==path+1);
                    }
                    if(new[]{1,5,6,13,15,19,40,42,52,59}.Contains(i))Draw(u,dir,"scene-"+i+"-"+path);
                }
                if(i==6){u.Win.Width=870;u.Win.Height=590;Draw(u,dir,"compact");}
                Click(u,"换题自测");
                var field=FindBox(u.Body);
                field.Text="wrong";Click(u,"核对答案");Check(!older.Atlas.Solved[i]);
                Click(u,"核对答案");Check(!older.Atlas.Solved[i]);
                field.Text=lesson.Quiz.Answer.Split('/')[0];Click(u,"核对答案");
                Check(older.Atlas.Solved[i] && older.Total==5 && older.Draft=="example");
                Click(u,"回看本课");Check(older.Atlas.Scene[i]==3);
                Click(u,"面试追问");Check(u.View==2 && FindList(u.Body).Items.Count==1);
                u.Render();Check(u.Editor.Text=="example");
                if(!string.IsNullOrEmpty(dir) && (i==7 || i==31 || i==Lesson.All.Length-1))
                    File.WriteAllText(Path.Combine(dir,"tutor-load-"+(i+1)+".log"),watch.ElapsedMilliseconds+" ms");
            }
            Check(Course.Decode(older.Encode()).Atlas.Solved.All(x=>x) && sliders==11 && experiments.All(x=>x));
            step=89;
            var track=new Course{Stage="map",Focus=2};
            track.Map[2].Weak=Book.Units[2].Items[3].Question;
            var guide=new Tutor(track,null);guide.Render(1);
            Click(guide,"补弱");Check(track.Atlas.Module==Lesson.ForCard(2,3));
            var route=Lesson.Routes[7];
            for(int n=0;n<route.Length-2;n++)track.Atlas.Solved[route[n]]=true;
            guide.OpenLesson(route[route.Length-2]);
            foreach(int id in route.Skip(route.Length-2)){
                Check(track.Atlas.Module==id);
                var course=Lesson.All[id];
                Click(guide,"下一步");Click(guide,"下一步");Click(guide,course.Frames[2][4+course.Right]);
                Click(guide,"换题自测");FindBox(guide.Body).Text=course.Quiz.Answer.Split('/')[0];Click(guide,"核对答案");
                if(id!=route.Last())Click(guide,"下一课");
            }
            Click(guide,"练习本模块");Check(track.Stage=="learn" && track.Focus==7 && track.Total==0);
            step=90;
            older.Begin();u.Render(4);Check(u.View==0);
            if(!string.IsNullOrEmpty(dir)) {
                using(var speech=new System.Speech.Synthesis.SpeechSynthesizer()){
                    var cn=speech.GetInstalledVoices().FirstOrDefault(v=>v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName=="zh");
                    if(cn!=null){
                        speech.SelectVoice(cn.VoiceInfo.Name);
                        using(var audio=new MemoryStream()){
                            speech.SetOutputToWaveStream(audio);
                            speech.Speak("任务已提交。");
                            speech.SetOutputToNull();Check(audio.Length>256);
                            File.WriteAllText(Path.Combine(dir,"tutor-voice-check.log"),"Chinese voice, synthesis OK. Bytes: "+audio.Length);
                        }
                    }
                }
            }
            step=91;CoachChecks(dir);
            step=92;PanelChecks(dir);
            return 0;
        }catch(Exception e) {
            if(!string.IsNullOrEmpty(dir))File.WriteAllText(Path.Combine(dir,"tutor-errors.log"),step+" "+e.ToString());
            return step;
        }
    }
    static ListBox FindList(DependencyObject root)=>FindControl<ListBox>(root);
    static TextBox FindBox(DependencyObject root)=>FindControl<TextBox>(root);
    static T FindControl<T>(DependencyObject root) where T:DependencyObject {
        if(root is T input)return input;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()){
            var found=FindControl<T>(child);if(found!=null)return found;
        }
        return null;
    }
}
}
