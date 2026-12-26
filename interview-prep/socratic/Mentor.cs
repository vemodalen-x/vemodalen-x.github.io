using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace WenZhi {
// Store only a bounded history of final receipts. Probes never change independent grades.
public sealed class Attempt {
    public string status;
    public long at;
    public bool helped;
    public bool Valid()=>at>0 && at<253402300799 && new[]{"correct","incorrect","partial"}.Contains(status);
}
public sealed class Advice {
    public string status,correction,follow,exercise,target;
    public int hours,mastery;
    public bool Final=>status!="ungraded";
    public bool Valid()=>Sound() && Chapter.All.Any(c=>c.Link.Topic==target);
    public bool ValidFor(int unit)=>Sound() && Lesson.All.Any(l=>l.Unit==unit && l.Topic==target);
    bool Sound()=>new[]{"correct","incorrect","partial","ungraded"}.Contains(status)
        && new[]{correction,follow,exercise}.All(x=>!string.IsNullOrWhiteSpace(x) && x.Length<=840)
        && mastery>=0 && mastery<=100
        && (Final?hours>=4 && hours<=336:hours==0);
    public string Label=>status=="correct"?"通过":status=="partial"?"部分达到":status=="incorrect"?"需要纠正":"需澄清 · 未计分";
}
public sealed partial class Drill {
    public Advice Probe,Review;
    public string Assignment;
    public string Prompt(Chapter c)=>string.IsNullOrWhiteSpace(Assignment)?c.Ask:c.Ask+"\n上次留题："+Assignment;
    public Attempt[] History;
    public bool ValidCoach()=>(Assignment==null || Assignment.Length<=840)
        && (History==null || History.Length<=5 && History.All(x=>x!=null && x.Valid()))
        && (Probe==null || Step>=4 && Probe.Valid())
        && (Review==null || Step==5 && Review.Valid() && Review.Final);
    public string Follow(Chapter c)=>Probe!=null?Probe.follow:Gap==0?c.Evidence:c.Limit;
    public void Apply(Advice a,DateTimeOffset now){
        if(a==null || !a.Valid() || (Step!=3 && Step!=4))throw new InvalidDataException();
        if(Step==3){Probe=a;Step=4;return;}
        if(!a.Final)return;
        Finish(a.status=="correct",now.UtcTicks);
        Review=a;
        History=(History??new Attempt[0]).Concat(new[]{new Attempt{at=now.ToUnixTimeSeconds(),
            status=a.status,helped=Assisted}}).Reverse().Take(5).Reverse().ToArray();
        Due=now.AddHours(a.hours).UtcTicks;
    }
}

sealed class MentorClient : IDisposable {
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WenZhiTutor","runtime");
    static readonly string Python=Path.Combine(Root,"dt","Scripts","python.exe");
    static readonly string Script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"socratic","mentor.py");
    public static bool Installed=>File.Exists(Python) && File.Exists(Script);
    Process worker;
    public void Dispose(){
        var p=worker;
        worker=null;
        if(p==null)return;
        try{p.StandardInput.Close();}catch(IOException){}catch(InvalidOperationException){}
        p.Dispose();
    }
    public Task<Advice> Ask(Chapter c,Drill d,CancellationToken cancel){
        return Request(new{
            question=d.Prompt(c),rubric=c.Rule+" "+c.Criteria,story=d.Story,example=c.Example,
            follow=d.Step==4?d.Follow(c):"",reply=d.Step==4?d.Reply:"",
            topic=c.Link.Topic,topics=Chapter.All.Where(x=>x.Track==c.Track).Select(x=>x.Link.Topic).ToArray(),
            history=d.History,helped=d.Assisted
        },cancel,-1);
    }
    public async Task<Advice> Request(object payload,CancellationToken cancel,int unit){
        var json=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=12};
        var prompt=json.Serialize(payload);
        if(!Installed)throw new FileNotFoundException();
        if(worker==null || worker.HasExited){
            Dispose();
            var info=new ProcessStartInfo(Python,"-I -B -u -X utf8 \""+Script+"\""){
                CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=Root,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8
            };
            worker=Process.Start(info);
            // Drain diagnostics without storing model input, paths or secrets in user logs.
            worker.BeginErrorReadLine();
        }
        var p=worker;
        var bytes=Encoding.UTF8.GetBytes(prompt+"\n");
        var pipe=p.StandardInput.BaseStream;
        await pipe.WriteAsync(bytes,0,bytes.Length,cancel);
        await pipe.FlushAsync(cancel);
        var read=p.StandardOutput.ReadLineAsync();
        if(await Task.WhenAny(read,Task.Delay(150000,cancel))!=read){
            cancel.ThrowIfCancellationRequested();
            throw new TimeoutException();
        }
        cancel.ThrowIfCancellationRequested();
        string line=await read;
        if(string.IsNullOrWhiteSpace(line) || line.Length>32000)throw new IOException();
        var result=json.Deserialize<Advice>(line);
        if(result==null || !(unit<0?result.Valid():result.ValidFor(unit)))throw new InvalidDataException();
        return result;
    }
}
public sealed partial class Tutor {
    readonly MentorClient mentor=new MentorClient();
    readonly System.Windows.Threading.DispatcherTimer idle=new System.Windows.Threading.DispatcherTimer{
        Interval=TimeSpan.FromMinutes(3)};
    CancellationTokenSource pending;
    void InitMentor(){
        idle.Tick+=(s,e)=>{idle.Stop();mentor.Dispose();};
        Win.Closed+=(s,e)=>{CancelMentor();idle.Stop();mentor.Dispose();};
    }
    void CancelMentor(){
        var request=pending;
        pending=null;
        if(request!=null){request.Cancel();mentor.Dispose();}
    }
    void AddMentor(Panel p,Panel actions,Chapter c,Drill d,TextBox input,Button a,Button b){
        bool first=d.Step==3;
        var go=ActionBtn(actions,first?"DeepTutor 动态追问":"DeepTutor 纠错并排课",()=>{},true);
        actions.Children.Remove(go);actions.Children.Insert(0,go);
        var stop=ActionBtn(actions,"取消生成",CancelMentor);
        stop.Visibility=Visibility.Collapsed;
        var info=Txt(p,MentorClient.Installed?"DeepTutor · 本机 Qwen3-4B，首次加载需等待。也可用旁边的离线选项。":
            "未检测到本机 DeepTutor。请运行 socratic 下的 setup-mentor.ps1，或使用离线选项。",13,Dim,false,6);
        Action enable=()=>go.IsEnabled=MentorClient.Installed && !string.IsNullOrWhiteSpace(input.Text);
        input.TextChanged+=(s,e)=>enable();enable();
        go.Click+=async(s,e)=>{
            if(pending!=null || !go.IsEnabled)return;
            idle.Stop();
            using(var source=new CancellationTokenSource()){
                pending=source;
                stop.Visibility=Visibility.Visible;
                go.IsEnabled=input.IsEnabled=a.IsEnabled=b.IsEnabled=false;
                info.Text="正在本机评估…  切换章节会取消生成，保留作答。";
                string failure="已取消。回答已保留。";
                try{
                    var result=await mentor.Ask(c,d,source.Token);
                    if(pending!=source || View!=6 || d!=Practice)return;
                    pending=null;
                    idle.Start();
                    if(!first && !result.Final){
                        failure="需要澄清，未计分。"+result.correction+"  "+result.follow+"  请补充后再提交。";
                        return;
                    }
                    d.Apply(result,DateTimeOffset.UtcNow);
                    RefreshCoach();
                }catch(OperationCanceledException){}
                catch(Exception ex){
                    if(pending==source){
                        failure=ex is TimeoutException?"评估超时。":ex is InvalidDataException?
                            "未取得有效评语。":"本机模型未能启动或连接中断，请检查安装、模型缓存和显存。";
                        failure+=" 回答已保留，可重试或使用离线选项。";
                        mentor.Dispose();
                    }
                }finally{
                    if(pending==source)pending=null;
                    if(View==6 && Practice==d && pending==null){
                        info.Text=failure;stop.Visibility=Visibility.Collapsed;
                        input.IsEnabled=true;enable();
                        a.IsEnabled=b.IsEnabled=!string.IsNullOrWhiteSpace(input.Text);
                    }
                }
            }
        };
    }
    void ReviewPlan(Chapter c,Drill d){
        var result=d.Review;
        if(result==null)return;
        var panel=Paper(16,"#E5F5EC");
        Txt(panel,"DeepTutor  ·  "+result.Label+"    /    "+result.hours+" 小时后复习",15,Green,true);
        Txt(panel,result.correction,15,Ink,false,7);
        Txt(panel,"下一项练习  ·  "+result.exercise,14,Ink,true,9);
        Txt(panel,"再想一步  ·  "+result.follow,14,Dim,false,6);
        var row=Row(panel,10);
        var target=Chapter.All.Single(x=>x.Link.Topic==result.target);
        ActionBtn(row,"看图解 · "+target.Link.Topic,()=>OpenLesson(target.LessonId));
        if(target!=c)ActionBtn(row,"练习 · "+target.Link.Topic,()=>CoachPage(target.Id));
    }
    internal bool Waiting=>pending!=null;
    internal void EndTest(){CancelMentor();idle.Stop();mentor.Dispose();}
}
}
