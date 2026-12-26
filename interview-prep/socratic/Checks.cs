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
    public static int Run(string dir) {
        int step=1;
        try {
            var c=new Course();var t=new Tutor(c,null);
            step=2; Draw(t,dir,"atlas");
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
