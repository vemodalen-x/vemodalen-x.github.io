using System;
using System.Windows;
using System.Windows.Controls;

namespace WenZhi {
public sealed partial class Tutor {
    // The experiment has its own inputs: changing them never changes the fixed quiz or mastery.
    bool Experiment(Panel parent){
        switch(LessonNow.Topic){
        case "关键路径":
            return Dial(parent,"训练天数",1,10,4,10,x=>Math.Max(x,6),x=>"审核固定 6 天，交付需 "+Math.Max(x,6)+" 天");
        case "掩码重叠":
            return Dial(parent,"交集像素",0,4,2,1,x=>x/(10-x),x=>"面积 6 和 4，IoU = "+(x/(10-x)).ToString("0.00")+"，Dice = "+(x/5).ToString("0.00"));
        case "透明度合成":
            return Dial(parent,"前景权重 %",0,100,25,200,x=>40+1.6*x,x=>"背景 40，前景 200 → "+(40+1.6*x).ToString("0.#"));
        case "平滑与滞后":
            return Dial(parent,"新观测权重 %",0,100,25,28,x=>8+.2*x,x=>"位置 8 → "+(8+.2*x).ToString("0.#")+"，目标 28");
        case "混淆矩阵":
            return Dial(parent,"误报数",0,90,8,1,x=>8/(8+x),x=>"命中 8，精确率 "+(800/(8+x)).ToString("0.#")+"%，召回率仍是 80%");
        case "反量化":
            return Dial(parent,"量化整数",100,120,104,5,x=>(x-100)*.25,x=>"零点 100，尺度 0.25 → "+((x-100)*.25).ToString("0.00"));
        case "按字节淘汰":
            return Dial(parent,"新值字节数",1,5,4,5,x=>x<=3?3:5,x=>x<=3?"淘汰 B，释放 3 字节":"淘汰 B、A，释放 5 字节");
        case "流量与指标":
            return Dial(parent,"入门机占比 %",0,100,90,12,x=>2+.1*x,x=>"分组错误率 12% 和 2%，合并为 "+(2+.1*x).ToString("0.#")+"%");
        case "任务验收":
            return Dial(parent,"正确但违规的次数",0,18,3,20,x=>18-x,x=>"合规 "+(18-x)+" / 20，通过率 "+(90-5*x)+"%");
        case "KV 缓存":
            return Dial(parent,"序列长度",1,16,5,64,x=>4*x,x=>"若每位置 4 KB，总量 "+(4*x)+" KB");
        case "试点净收益":
            return Dial(parent,"核验分钟数",0,20,5,30,x=>10+x,x=>"总耗时 "+(10+x)+" 分钟，"+(x>10?"多花 ":"节省 ")+Math.Abs(10-x)+" 分钟");
        default:return false;
        }
    }
    static bool Dial(Panel parent,string label,int min,int max,int initial,double ceiling,
        Func<double,double> measure,Func<double,string> explain){
        var title=Txt(parent,"",14,Ink,true);
        var slider=new Slider{Minimum=min,Maximum=max,Value=initial,TickFrequency=1,SmallChange=1,
            IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(0,12,0,8)};
        System.Windows.Automation.AutomationProperties.SetName(slider,label);
        parent.Children.Add(slider);
        var track=new Grid{Height=8,Background=Brush("#E2EBF3")};
        track.ColumnDefinitions.Add(new ColumnDefinition());
        track.ColumnDefinitions.Add(new ColumnDefinition());
        track.Children.Add(new Border{Background=Brush(Green)});
        parent.Children.Add(track);
        var value=Txt(parent,"",14,Green,true,8);
        Action redraw=()=>{
            var x=slider.Value;
            title.Text="拖动实验  ·  "+label+"   "+x;
            var y=measure(x);
            track.ColumnDefinitions[0].Width=new GridLength(y,GridUnitType.Star);
            track.ColumnDefinitions[1].Width=new GridLength(ceiling-y,GridUnitType.Star);
            value.Text=explain(x);
        };
        slider.ValueChanged+=(s,e)=>redraw();
        redraw();
        var reset=ActionBtn(parent,"还原实验",()=>slider.Value=initial);
        reset.Margin=new Thickness(0,9,0,0);
        return true;
    }
}
}
