using System;
using System.Windows.Controls;

namespace WenZhi {
static partial class SceneArt {
    // All branches share the same canvas, axes and units. Reveal the answer only after prediction.
    static Canvas Lab(Plot g,Lesson lesson,int s,int path){
        var d=lesson.Art;
        bool changed=s>0, final=s==3, good=path==lesson.Right;
        string ink=final?(good?Mint:Orange):Blue, fill=final?(good?Leaf:Apricot):Ice;
        int p=final?path:0;
        string result=d[d.Length-2+p];
        string caption=s==0?"观察起点":s==1?"新条件":s==2?"先做选择":good?"符合条件":"检查假设";
        g.Tag(80,28,caption,ink,fill,124);
        g.Text(428,28,lesson.Topic,Gray,15);
        switch(d[0]){
        case "bar":{
            int a=int.Parse(d[2]),b=int.Parse(d[4]);
            double scale=318.0/Math.Max(a,b);
            for(int i=0;i<2;i++){
                int y=65+i*63, v=i==0?a:b;
                bool visible=i==0 || changed;
                g.Text(58,y+19,d[1+2*i],Gray,14);
                g.Box(112,y,318,38,White,6);
                if(visible)g.Bar(112,y,scale*v,"",i==0?Blue:Mint,White,true);
                g.Text(489,y+19,visible?v+" "+d[5]:"?",visible?Dark:Gray,16);
            }
            if(final)g.Tag(280,210,result,ink,fill,350);
            else g.Text(280,210,s==2?"选择下方答案，对照计算过程":"同一刻度 · "+d[5],Gray);
            break;
        }
        case "flow":{
            for(int i=0;i<3;i++){
                int x=96+i*184;
                bool show=i<=s || (i==2 && s==1 && lesson.Code=="E3");
                if(i>0)g.Flow(x-113,x-72,110,show?Blue:Line,show && s==i);
                g.Box(x-68,82,136,56,show?White:Light,10,show?Blue:Line);
                g.Text(x,110,show?d[i+1]:"···",show?Dark:Gray);
            }
            g.Stroke(464,139,464,161,Line);
            for(int i=0;i<2;i++){
                int x=152+i*256;
                bool on=final && i==p;
                g.Stroke(464,161,x,161,on?ink:Line);
                g.Stroke(x,161,x,181,on?ink:Line);
                g.Box(x-111,181,222,48,on?fill:White,9,on?ink:Line);
                g.Text(x,205,final?d[4+i]:s==2?lesson.Frames[2][4+i]:"路径 "+(i+1),on?ink:Gray);
            }
            break;
        }
        case "seq":{
            string[] items=d[!changed && d.Length==7?6:1].Split(' ');
            int step=Math.Min(85,480/items.Length);
            for(int i=0;i<items.Length;i++){
                int x=280+(2*i-items.Length+1)*step/2;
                bool selected=final && d[2+p].Contains(i.ToString());
                g.Text(x,76,lesson.Code=="C8"?"["+i+"]":(i+1).ToString(),Gray,13);
                g.Box(x-step/2+4,93,step-8,60,selected?fill:White,9,selected?ink:Line);
                g.Text(x,123,items[i],selected?ink:Dark,20);
                if(selected)g.Dot(x,168,4,ink);
                if(changed && i>0 && !final)g.Flow(x-step+12,x-12,169,Blue,s==1);
            }
            g.Text(280,209,final?d[4+p]:s==2?lesson.Frames[2][1]:lesson.Code=="M1"?(changed?"验证损失":"训练损失"):"按位置从左向右读",ink);
            break;
        }
        case "mask":{
            for(int i=0;i<8;i++){
                bool both=i==4 || i==5;
                int x=45+59*i;
                if(i<6)g.Box(x,66,53,45,Ice,6,Blue);
                if(changed && i>=4)g.Box(x,118,53,45,Leaf,6,Mint);
                if(changed && both){
                    g.Box(x+21,99,11,30,Orange,4);
                    g.Dot(x+26,114,5,White);
                }
                if(final){
                    g.Dot(x+26,177,4,ink);
                    if(p==1 && both)g.Dot(x+26,189,4,ink);
                }
            }
            g.Text(280,214,final?result+(p==0?"  =  2 / 8":"  =  4 / 10"):changed?"蓝：预测     绿：真值     橙：同一位置":"预测掩码  ·  6 个像素",ink);
            break;
        }
        case "matrix":{
            g.Text(257,63,"预测为正");g.Text(414,63,"预测为负");
            int[] vals=changed?new[]{8,2,8,82}:new[]{0,10,0,90};
            for(int i=0;i<4;i++){
                int x=257+i%2*157,y=101+i/2*62;
                if(i%2==0)g.Text(103,y,i==0?"真实为正":"真实为负");
                bool on=final && (p==0?i%2==0:i<2);
                g.Box(x-72,y-27,144,54,on?fill:White,7,on?ink:Line);
                g.Text(x,y,new[]{"命中","漏检","误报","排除"}[i]+"   "+vals[i],on?ink:Dark,17);
            }
            g.Text(280,219,final?result+(p==0?"   8 / 16":"   8 / 10"):changed?"观察「命中」所在的行与列":"全部预测为负",ink);
            break;
        }
        case "mix":{
            int a=int.Parse(d[2]),b=int.Parse(d[4]);
            g.Bar(70,75,changed?105:210,d[1]+" "+a,Ice,Blue,true);
            g.Bar(changed?175:280,75,changed?315:210,d[3]+" "+b,Leaf,Mint,true);
            g.Text(280,134,changed?"25%     :     75%":"两个输入 · 等宽展示",Gray,13);
            g.Stroke(70,176,490,176,Line,4);
            g.Dot(70,176,6,Mint);g.Dot(490,176,6,Blue);
            g.Text(70,201,b.ToString());g.Text(490,201,a.ToString());
            if(final){
                int answer=int.Parse(d[6+p]);
                double x=70+420.0*(answer-b)/(a-b);
                g.Dot(x,176,9,ink);g.Tag(x,211,answer.ToString(),ink,fill,82);
            }
            break;
        }
        case "alias":{
            bool separate=final && p==0;
            for(int i=0;i<3;i++){
                int y=72+i*57,target=separate?y:129;
                g.Tag(106,y,"rows["+i+"]",Blue,Ice);
                g.Stroke(160,y,353,target,changed && i==0?ink:Gray,2.5);
                if(separate || i==1){
                    bool write=changed && (!separate || i==0);
                    g.Tag(413,target,write?"[ 9 ]":"[ 0 ]",write?ink:Gray,write?fill:White,120);
                }
            }
            g.Text(280,225,final?result:changed?"写入 rows[0][0] = 9":"rows = [[0]] × 3",ink);
            break;
        }
        case "links":{
            string nodes=final?(p==0?"ABCB":"ACB"):"ABC";
            Func<int,int> pos=i=>280+(2*i-nodes.Length+1)*61;
            for(int i=0;i<3;i++){
                char key="ABC"[i];int x=158+i*122;
                var color=changed && key=='B'?ink:Gray;
                g.Tag(x,73,"键 "+key,color,White,85);
                g.Stroke(x,90,pos(nodes.LastIndexOf(key)),145,color);
            }
            for(int i=0;i<nodes.Length;i++){
                int x=pos(i);
                if(i>0){g.Flow(x-83,x-39,156,Gray,false);g.Flow(x-39,x-83,172,Gray,false);}
                bool on=changed && nodes[i]=='B';
                g.Box(x-34,144,68,42,on?fill:White,7,on?ink:Line);
                g.Text(x,165,nodes[i].ToString(),on?ink:Dark,18);
            }
            g.Text(280,216,final?result:changed?"访问 B · 哪些指针要更新？":"最久未用    →    最近使用",ink);
            break;
        }
        case "race":{
            for(int i=0;i<2;i++){
                int y=88+i*71;
                g.Tag(74,y,"执行器 "+(i+1),Gray,White);
                g.Flow(134,191,y,Blue,changed);
                g.Tag(252,y,changed?"读到空":"查同一键",Blue,Ice);
                if(final){
                    g.Flow(313,369,y,ink,true);
                    g.Tag(442,y,i==1 && p==1?"写入冲突":"创建 "+(i+1),ink,fill,134);
                }
            }
            g.Text(280,216,final?result:changed?"两次查询都早于写入":"时间从左到右",ink);
            break;
        }
        default:throw new InvalidOperationException("未知图解类型："+d[0]);
        }
        return g.C;
    }
}
}
