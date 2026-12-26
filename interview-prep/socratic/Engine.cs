using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Globalization;
using System.Text.RegularExpressions;

namespace WenZhi {
public sealed class Item {
    public string Question, Answer, Probe, Why;
    public Item Alternate;
    public Item(string line) {
        var a = line.Split('|');
        if ((a.Length != 4 && a.Length != 6) || a.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException(line);
        Question = a[0]; Answer = a[1]; Probe = a[2]; Why = a[3];
        if(a.Length==6) Alternate=new Item(a[4]+"|"+a[5]+"|新条件改变了哪一个输入？|"+Why);
    }
    public bool Accept(string input) {
        string s = Regex.Replace(input.Trim().Normalize(NormalizationForm.FormKC), @"\s+", " ").TrimEnd('。','.','！','!').Replace('−','-');
        decimal n, v;
        var format = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (decimal.TryParse(Answer,format,CultureInfo.InvariantCulture,out n)) {
            if (Question.Contains("百分") && s.EndsWith("%")) s=s.Substring(0,s.Length-1).Trim();
            return decimal.TryParse(s,format,CultureInfo.InvariantCulture,out v) && v==n;
        }
        if(Answer.Split('/').Contains("否") && new[]{"不","不行","不可以","不允许","不对","不一定","不能","no"}.Contains(s.ToLowerInvariant()))return true;
        if(Answer.Split('/').Contains("是") && new[]{"对","是的","yes"}.Contains(s.ToLowerInvariant()))return true;
        return Answer.Split('/').Any(x=>string.Equals(x,s.Replace(" ",""),StringComparison.OrdinalIgnoreCase));
    }
}
public sealed class Unit {
    public string Name, Teach, Criteria, Defense, Standard;
    public List<Item> Items = new List<Item>();
}
public static class Book {
    public static readonly List<Unit> Units = new List<Unit>();
    public static readonly List<string> Bank = new List<string>();
    public static readonly int[] Placement = {0,2,6,5};
    public static readonly int[] Mixed = {6,3,1,7,0,5,4,2};
    public static readonly string[] Labels = {"尚未掌握","有印象","能跟上","可借助完成","能独立完成","能讲给别人"};
    public static Item Capstone = new Item("某工单 Agent 接到 100 单，80 单给出正确方案。其中 5 单未经授权，另有 3 单重复派工。以所有分派工单为分母，安全且正确的交付率为百分之几？|72|哪些回答虽正确，业务却不可接受？|两类失败不重叠，80 − 5 − 3 = 72。分母包含所有分派工单。");
    public static Stream Resource(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }
    public static string Text(string n) { using(var reader=new StreamReader(Resource(n))) return reader.ReadToEnd(); }
    static Book() {
        foreach(var raw in Text("Cases.txt").Split('\n')) {
            var s=raw.Trim();
            if(s.Length==0) continue;
            if(s.StartsWith("#")) {
                var fields=s.Substring(1).Split('|');
                Units.Add(new Unit {Name=fields[0],Teach=fields[1],Criteria=fields[2],Defense=fields[3],Standard=fields[4]});
            } else Units.Last().Items.Add(new Item(s));
        }
        if(Units.Count!=8 || Units.Any(x=>x.Items.Count!=10)) throw new InvalidDataException("题库结构异常");
        foreach(var file in new[]{"question-bank.md","fde-2026-job-search-guide.md"})
            foreach(var row in Text(file).Split('\n')) {
                var m=Regex.Match(row,@"^(?:-|\d+\.) \*\*((?:[A-Z]\d+|FDE-Q\d+).*?)\*\*(.*)");
                if(m.Success) Bank.Add(m.Groups[1].Value+"   "+m.Groups[2].Value.Trim().TrimStart('：','·').Trim());
            }
    }
}
public sealed class Skill {
    public int Level, Miss, Checks, Seen, Placement=-1;
    public int First=-1;
    public bool Edge, Explained, Defended;
    public long Due;
    public string Weak="";
}
public sealed class Course {
    public Interviews Mock=new Interviews();
    public CoachBook Coach=new CoachBook();
    public AtlasProgress Atlas=new AtlasProgress();
    public int Version=1, Focus, Step, Card, Tries, Difficulty, Target=4, Turns, ReturnTo=-1;
    public string Stage="intro", Note="", Draft="", Previous="", LastQuestion="";
    public bool Helped, Review, Teaching, Alternate;
    public Skill[] Map=Enumerable.Range(0,8).Select(_=>new Skill()).ToArray();
    public Unit Topic => Book.Units[Focus];
    public Skill Node => Map[Focus];
    public Item Current => Stage=="exam" && Step==8 ? Book.Capstone :
        Alternate ? Topic.Items[Card].Alternate : Topic.Items[Card];
    public bool Asking => Stage=="diagnostic" || Stage=="learn" || Stage=="exam";
    public bool Ready => Map.All(s=>s.Level>=Target);
    public int Total => (int)Math.Round(Map.Sum(m=>m.Level)*100.0/40);
    public string Prompt => Teaching ? (Node.Level==3?Topic.Defense:Topic.Teach) : Current.Question;
    public string Status() {
        if(Stage=="exam") return "综合测验   /   "+(Step+1)+"  ·  9";
        if(Stage=="diagnostic") return "起点诊断   /   "+(Step+1)+"  ·  4";
        if(Teaching) return Node.Level==3?"反方追问   /   开放题自评":"教给别人   /   开放题自评";
        return (Alternate?"换题验证":"引导练习")+"   /   第 "+Math.Min(5,Node.Level+1)+" 阶";
    }
    public void Begin() {
        Coach.Open=false;
        Stage="diagnostic"; Step=0; Focus=Book.Placement[0]; Card=0; Note="先做四道小题，逐题作答。诊断结束前不公布答案。";
    }
    void Clear() { Tries=0; Draft=""; Helped=false; Teaching=false; Alternate=false; }
    public int Suggest() {
        return Enumerable.Range(0,8).OrderBy(i=>Map[i].Level).ThenBy(i=>Map[i].Placement).ThenBy(i=>Map[i].Checks).First();
    }
    public void Select(int i) {
        Coach.Open=false;
        Clear(); Stage="learn"; Focus=i; Step=0; Review=false; ReturnTo=-1;
        Note=""; Previous=""; LastQuestion="";
        if (Ready) { StartExam(); return; }
        if (Node.Level>=Target) { Stage="map"; Note="这个模块已达标。请先巩固其他模块。"; return; }
        Schedule();
    }
    void Schedule() {
        if(Node.Level==4 && Node.Edge) { Teaching=true; Card=8; return; }
        int pair=Node.Level*2;
        Card=Node.Level==4 ? 8 : Node.First==pair ? pair+1 : Node.First==pair+1 ? pair : pair+(Difficulty>0?1:0);
        if(Node.Due>0 && Node.Due<=DateTime.UtcNow.Ticks) {
            Review=true;
            Card=Math.Min(8,Node.Level>0?2*Node.Level-1:0);
        }
    }
    public void StartExam() {
        Clear(); Stage="exam"; Step=0; Card=9; Focus=Book.Mixed[0]; Review=false;
        Previous=""; LastQuestion=""; Note="每个模块一道独立题，最后一道为综合案例。答错会返回相应模块。";
    }
    public void Change(int delta) {
        if(Stage!="learn" || Review || Teaching || Tries>0 || Helped || Node.First>=0) return;
        Difficulty=delta; Card=Node.Level==4 ? 8 : Node.Level*2+(delta>0?1:0);
        Draft=""; Previous=""; Note=delta>0?"换到同阶段的挑战题。":"换到同阶段的基础题。";
    }
    void Weakness() {
        Node.Miss++; Node.Weak=Prompt;
    }
    void Lower() {
        Node.Level=Math.Max(0,Node.Level-1); Node.First=-1; Node.Edge=false; Node.Explained=false; Node.Due=0;
        if(Node.Level<4)Node.Defended=false;
    }
    public void Submit(string raw,bool reveal=false) {
        if(!Asking || (!reveal && string.IsNullOrWhiteSpace(raw))) return;
        Previous=raw.Trim(); LastQuestion=Prompt; Draft="";
        if(Teaching) {
            if(!reveal) {Stage="rubric"; return;}
            Node.Edge=false; Weakness(); Teaching=false; Helped=true; Card=Node.Level*2; Node.First=-1;
            Note="讲解要点："+(Node.Level==3?Topic.Standard:Topic.Criteria)+"。先重新验证边界条件。"; return;
        }
        bool ok=!reveal && Current.Accept(raw);
        Node.Seen++;
        if(Stage=="diagnostic") {
            Node.Placement=ok?1:0;
            if(!ok) Weakness();
            Previous=""; LastQuestion="";
            if(++Step<4) { Focus=Book.Placement[Step]; Card=Step; return; }
            Step=0; Stage="map"; Focus=Suggest();
            Note="诊断结果："+Map.Count(s=>s.Placement==1)+" / 4。未测模块不作推断。单题不升级，每一级都要两次不同的独立检验。";
            return;
        }
        if(Stage=="exam") {
            if(!ok) {
                if(Step==8) Focus=6;
                Weakness(); Lower();
                string error=Previous, question=LastQuestion;
                int old=Step;
                Select(Focus); Previous=error; LastQuestion=question;
                Note="测验第 "+(old+1)+" 题未通过。回到「"+Topic.Name+"」补练，再重新测验。"; return;
            }
            Previous=""; LastQuestion="";
            if(++Step==9) {Stage="done"; Note="9 道测验均已通过。可在能力地图回看薄弱点。"; return;}
            if(Step<8) Focus=Book.Mixed[Step];
            Note=""; return;
        }
        if(Review) {
            Review=false;
            if(!ok) {
                Weakness(); Lower(); ReturnTo=-1;
                Note="间隔复习未通过，已回到 "+Node.Level+" 级。"+(reveal?Current.Why:Current.Probe);
                Schedule(); Helped=true; return;
            }
            Node.Due=DateTime.UtcNow.AddDays(7).Ticks;
            int resume=ReturnTo>=0?ReturnTo:Focus;
            Select(resume); Note="间隔复习通过，继续原来的学习。"; return;
        }
        if(!ok) {
            Weakness(); Helped=true;
            if(!reveal && ++Tries==1) {
                Note="先缩小问题。"+Current.Probe;
                return;
            }
            string explanation=Alternate?"对照原题的做法，重新检查输入和条件。":Current.Why;
            Note="上一题答案："+Current.Answer.Split('/')[0]+"。"+explanation+"  换一个情境再试，这一题不计升级。";
            Alternate=!Alternate; Tries=0; return;
        }
        int oldCard=Card;
        bool credit=!Helped;
        Clear();
        string message;
        if(!credit) {
            message="这次借助了反馈。换回独立检验，不累积本次成绩。";
            Schedule();
            if(Card==oldCard && Node.First<0 && Card<8) Card^=1;
        } else if(Node.Level==4) {
            Node.Edge=true; Node.Checks++; Schedule();
            message="边界情形已通过。现在请用自己的话教给一位新人。";
        } else {
            Node.Checks++;
            if(Node.First>=0 && Node.First!=Card && Node.Level==3) {
                Teaching=true; Note="两次独立检验已完成。请回应一位持不同观点的同事。"; return;
            } else if(Node.First>=0 && Node.First!=Card) {
                Promote();
                message=Topic.Name+" 升至 "+Node.Level+" / 5。下次复习已安排。";
            } else {
                Node.First=Card; message="已记录一次独立作答。再换一个角度验证。";
            }
            Next();
        }
        if(Stage=="learn") Note=message;
    }
    public void Assess(bool pass) {
        if(Stage!="rubric") return;
        if(pass) {
            if(Node.Level==3) Node.Defended=true; else Node.Explained=true;
            Promote(); Clear(); Stage="learn"; Next(); if(Stage=="learn") Note="已记录独立检验与讲解自评。";
        } else {
            Weakness(); Clear(); Stage="learn"; Node.Edge=false; Node.First=-1; Schedule(); Note="重新做独立检验，再组织一次解释。";
        }
    }
    void Promote() {
        Node.Level++; Node.First=-1; Node.Due=DateTime.UtcNow.AddDays(new[]{0,1,2,4,7,14}[Node.Level]).Ticks;
    }
    void Next() {
        if(Ready) { Stage="map"; Note="所有模块均已达标，下一步完成九题综合测验。"; return; }
        if(Node.Level>=Target) Focus=Suggest();
        Schedule();
        if(++Turns%2!=0 || Review || Teaching) return;
        var due=Enumerable.Range(0,8).Where(i=>i!=Focus && Map[i].Due>0 && Map[i].Due<=DateTime.UtcNow.Ticks).OrderBy(i=>Map[i].Due).DefaultIfEmpty(-1).First();
        if(due>=0) { ReturnTo=Focus; Focus=due; Review=true; Card=Math.Min(8,Math.Max(0,2*Node.Level-1)); }
    }
    public string Encode() {
        using(var stream=new MemoryStream()) {
            new DataContractJsonSerializer(typeof(Course)).WriteObject(stream,this);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }
    public static Course Decode(string json) {
        if(json.Length>2000000) throw new InvalidDataException();
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json))) {
            var c=(Course)new DataContractJsonSerializer(typeof(Course)).ReadObject(stream);
            if(c==null || c.Version!=1 || c.Map==null || c.Map.Length!=8 || c.Map.Any(x=>x==null || x.Level<0 || x.Level>5 || x.Due<0 || x.Due>DateTime.MaxValue.Ticks || x.Weak==null || x.First < -1 || x.First>7)
                || c.Focus<0 || c.Focus>7 || c.ReturnTo < -1 || c.ReturnTo>7 || c.Card<0 || c.Card>9 || c.Step<0 || c.Step>9
                || (c.Target!=4 && c.Target!=5) || c.Note==null || c.Previous==null || c.Draft==null || c.LastQuestion==null
                || (c.Alternate && (c.Card>=9 || !c.Helped || c.Stage!="learn"))
                || (c.Stage=="learn" && (c.Card==9 || (c.Node.Level>=c.Target && !c.Review)))
                || !new[]{"intro","diagnostic","map","learn","rubric","exam","done"}.Contains(c.Stage)
                || (c.Stage=="diagnostic" && c.Step>=4) || (c.Stage=="exam" && c.Step>=9)
                || (c.Stage=="rubric" && (!c.Teaching || (c.Node.Level!=4 && c.Node.Level!=3)))) throw new InvalidDataException();
            if(c.Atlas==null || !c.Atlas.Valid())c.Atlas=new AtlasProgress{Open=c.Stage=="intro"};
            if(c.Mock==null)c.Mock=new Interviews();
            else if(!c.Mock.Valid())throw new InvalidDataException("模拟面试记录格式错误");
            if(c.Coach==null)c.Coach=new CoachBook{Open=false};
            else if(!c.Coach.Valid())throw new InvalidDataException("家教手记格式错误");
            return c;
        }
    }
}
}
