using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace WenZhi {
static partial class SceneArt {
    const string Dark="#203B58", Gray="#59718D", Blue="#3264D3", Mint="#087E70", Orange="#AF5622",
        Ice="#DBE8FE", Leaf="#D3F0E4", Apricot="#FFE3CB", Light="#EFF4FC", Line="#BBCDE0", White="#FFFFFF";
    static SolidColorBrush B(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    sealed class Plot {
        public Canvas C=new Canvas{Width=560,Height=250,ClipToBounds=true};
        readonly bool animate;
        public Plot(bool motion){
            animate=motion;
            Box(0,0,560,250,Light,16);
            for(int x=14;x<560;x+=22)for(int y=14;y<250;y+=22)Dot(x,y,1,"#D9E4F3");
        }
        void Put(UIElement el,double x,double y){Canvas.SetLeft(el,x);Canvas.SetTop(el,y);C.Children.Add(el);}
        public void Box(double x,double y,double w,double h,string color,int r=8,string edge=null) {
            Put(new Rectangle{Width=w,Height=h,Fill=B(color),RadiusX=r,RadiusY=r,Stroke=edge==null?null:B(edge),StrokeThickness=1.5},x,y);
        }
        public void Dot(double x,double y,double r,string color) {
            Put(new Ellipse{Width=2*r,Height=2*r,Fill=B(color)},x-r,y-r);
        }
        public void Text(double x,double y,string text,string color=Dark,double size=15,bool strong=true){
            var t=new TextBlock{Text=text,Foreground=B(color),FontWeight=strong?FontWeights.Bold:FontWeights.Normal,FontSize=size};
            t.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));Put(t,x-t.DesiredSize.Width/2,y-t.DesiredSize.Height/2);
        }
        public void Tag(double x,double y,string text,string color,string bg,int w=108) {
            Box(x-w/2.0,y-16,w,32,bg,16);Text(x,y,text,color,14);
        }
        public void Stroke(double x,double y,double a,double b,string color=Line,double w=2){
            Put(new Line{X1=x,X2=a,Y1=y,Y2=b,Stroke=B(color),StrokeThickness=w,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round},0,0);
        }
        public void Flow(double start,double end,double y,string color,bool moving) {
            Stroke(start,y,end,y,color,2.5);
            int d=end>start?1:-1;
            Stroke(end-d*7,y-6,end,y,color,2.5);Stroke(end-d*7,y+6,end,y,color,2.5);
            if(!moving)return;
            var packet=new Ellipse{Fill=B(color),Stroke=B(White),StrokeThickness=2,Width=14,Height=14};
            Put(packet,(start+end)/2-7,y-7);
            if(animate) packet.BeginAnimation(Canvas.LeftProperty,new DoubleAnimation(start-7,end-7,TimeSpan.FromSeconds(1.6)){RepeatBehavior=new RepeatBehavior(3)});
        }
        public void Bar(double x,double y,double w,string text,string fill,string ink,bool grow=false) {
            Box(x,y,w,38,fill,6);
            if(grow && animate)((Rectangle)C.Children[C.Children.Count-1]).BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(0,w,TimeSpan.FromMilliseconds(380)));
            Text(x+w/2,y+19,text,ink,14);
        }
    }
    public static Canvas Make(int module,int s,int path,bool motion){
        var g=new Plot(motion);bool last=s==3, b=last && path==1;
        if(Lesson.All[module].Art!=null)return Lab(g,Lesson.All[module],s,path);
        switch(module){
            case 0: {
                int days=s==0?8:4;
                for(int i=0;i<=8;i++) {
                    int x=101+50*i;g.Stroke(x,55,x,183,"#D5DFEB",1);
                    g.Text(x,36,i+" 天",Gray,12);
                }
                g.Text(51,87,"训练");g.Text(51,146,"审核");
                g.Bar(101,68,days*50,days+" 天",Ice,Blue,true);
                g.Bar(101,127,300,"6 天",Leaf,Mint);
                if(last){
                    int x=b?401:301;g.Stroke(x,58,x,188,b?Mint:Orange,3);
                    g.Tag(x,211,b?"可以交付":"还差 2 天",b?Mint:Orange,b?Leaf:Apricot);
                }else g.Text(280,211,s==0?"两条链路同时开始":s==1?"训练快了 4 天":"最早交付日  ？");
                break;
            }
            case 1: {
                g.Box(21,23,518,167,White,12);
                g.Stroke(41,163,519,163);
                int x1=s==0?119:s==1?255:424,x2=s==0?424:s==1?302:119;
                bool mask=s==2;
                Action<int,string,string> person=(x,col,label)=>{
                    g.Dot(x,93,17,col);g.Box(x-26,115,52,47,col,15);
                    g.Text(x,53,label,col,17);
                };
                person(x1,mask?Gray:Blue,mask?"?":"A");person(x2,mask?Gray:Orange,mask?"?":"B");
                if(s==1)g.Box(219,34,74,135,"#BCCBDA",4);
                if(s==0 || last)g.Box((b?x2:x1)-44,34,88,143,"#00000000",8,b?Orange:Mint);
                if(s<2){g.Flow(145,210,99,Blue,true);g.Flow(410,345,99,Orange,true);}
                g.Text(280,218,new[]{"两人相向而行","发生遮挡，短时失去目标","两人错身，目标在哪边？",b?"锁定了 B  ·  身份切换":"锁定了 A  ·  轨迹接续"}[s],b?Orange:Dark);
                break;
            }
            case 2: {
                for(int i=0;i<100;i++){
                    bool hard=i%10==0, picked=i%10<=1;
                    g.Box(36+(i%10)*19,31+(i/10)*19,15,15,hard?"#EB9B51":s>0&&!picked?"#D9E2EF":"#6496EF",3);
                }
                g.Text(391,50,s==0?"总体  ·  100 张":last&&b?"按总体权重":"抽检  ·  20 张",Gray,16);
                double ratio=s==0||b?0.1:0.5;
                g.Box(269,83,248,29,"#6496EF",3);
                g.Box(269,83,248*ratio,29,"#EB9B51",3);
                g.Text(392,137,"难例 "+(ratio*100)+"%    普通 "+(100-ratio*100)+"%",Dark,15);
                g.Tag(390,188,last?(b?"估计错误率 10%":"抽检错误率 50%"):s==0?"橙色为难例":"深色为抽检样本",b?Mint:Blue,b?Leaf:Ice,182);
                break;
            }
            case 3: {
                for(int i=0;i<2;i++){
                    int y=83+90*i,len=s<2?63:i==0?36:90;
                    string c=i==0?Blue:Mint;
                    g.Text(54,y,"设备 "+(i==0?"A":"B"),c);
                    g.Stroke(110,y,501,y);
                    for(int j=0;j<=4;j++){
                        int x=119+len*j;
                        if(j>0)g.Stroke(x-len,y,x,y,c,4);
                        g.Dot(x,y,6,c);g.Text(x,y+23,(100+j).ToString(),Gray,12);
                    }
                    g.Text(255,y-28,s==0?"整数 104":s==1?"相对零点  +4":i==0?"每步 0.10":"每步 0.25",c,14);
                    if(last)g.Tag(499,y-29,i==0?"0.40":"1.00",c,i==0?Ice:Leaf,74);
                }
                if(last)g.Text(280,226,b?"编号相同，实际距离不同":"四步分别走了 0.40 和 1.00",b?Orange:Mint,14);
                break;
            }
            case 4: {
                string keys=new[]{"ABC","BCA","BCA",b?"CAD":"BCD"}[s];
                g.Text(96,41,"最久未用",Gray,14);g.Text(460,41,"最近使用",Gray,14);
                g.Flow(153,41,402,Gray,false);
                for(int j=0;j<3;j++){
                    int k=keys[j]-'A';
                    g.Box(43+166*j,78,141,94,new[]{Ice,Apricot,"#E6DDFB",Leaf}[k],13);
                    g.Text(113+166*j,124,keys[j].ToString(),new[]{Blue,Orange,"#7450AF",Mint}[k],32);
                }
                if(s==1)g.Flow(105,450,185,Blue,true);
                g.Text(280,215,new[]{"依次写入  A  →  B  →  C","读取 A，刷新到右端","写入 D  ·  需要一个空位",b?"已淘汰 B  ·  保留最近读取的 A":"淘汰 A  ·  忽略了读取操作"}[s],last&&!b?Orange:Dark);
                break;
            }
            case 5: {
                g.Text(280,29,"流量分布     ·     蓝色 入门机     /     绿色 高端机",Gray,14);
                for(int j=0;j<(s==0?1:2);j++){
                    int y=66+65*j;
                    double ratio=(j==0 || last&&!b) ? 0.9 : 0.1;
                    g.Text(52,y+14,j==0?"旧版":"新版");
                    g.Box(95,y,343,29,"#4AAB96",4);
                    g.Box(95,y,ratio*343,29,"#5389DF",4);
                    g.Text(ratio>.5?240:285,y+14,"90%",White,15);
                    g.Text(492,y+14,j==0?"9.1%":ratio>.5?"11%":"3%",Dark,18);
                }
                g.Text(280,206,s==0?"错误率  ·  入门机 10%   /   高端机 1%":
                    last&&!b?"同样的流量权重，错误率升高 1.9 个百分点":"新版  ·  入门机 12%   /   高端机 2%",last?Orange:Dark,15);
                break;
            }
            case 6: {
                // Three independent actors: a client, a durable registry, and a work queue.
                g.Tag(87,36,"助手",Blue,Ice,85);g.Tag(280,36,"任务服务","#6945A8","#E6DCFA",112);
                g.Tag(472,36,"执行队列",Mint,Leaf,112);
                g.Stroke(86,88,86,104,Blue,3);g.Dot(86,83,6,Blue);
                g.Box(45,100,82,64,Blue,17);g.Box(53,108,66,42,White,12);
                g.Dot(73,128,5,Blue);g.Dot(99,128,5,Blue);
                g.Box(36,117,8,26,Blue,4);g.Box(128,117,8,26,Blue,4);
                for(int i=0;i<3;i++){
                    int y=85+30*i;
                    g.Box(235,y,90,26,"#7754BE",6);g.Dot(249,y+13,3.5,White);g.Stroke(265,y+13,309,y+13,"#D8C3F9",3);
                }
                g.Box(421,82,102,96,White,10,"#93CABF");
                for(int j=0;j<2;j++){
                    bool used=j==0?s>0:last&&!b;
                    g.Box(431,92+j*42,82,34,used?j==0?Leaf:Apricot:Light,6);
                    g.Text(472,109+j*42,used?"J"+(42+j):"—",used?j==0?Mint:Orange:Gray,16);
                }
                g.Flow(144,226,112,last&&!b?Orange:Blue,s==0||last);
                g.Text(185,91,last&&!b?"K8":"K7",last&&!b?Orange:Blue);
                if(s>=1){g.Flow(333,412,112,last&&!b?Orange:Mint,s==1||last&&!b);g.Text(372,91,last&&!b?"新增":"登记",Mint,13);}
                if(s==2 || last&&b){
                    g.Flow(225,s==2?190:145,151,s==2?Orange:Mint,true);
                    if(s==2){g.Stroke(166,145,178,157,Orange,3);g.Stroke(166,157,178,145,Orange,3);}
                }
                g.Text(280,214,new[]{"请求 K7 正在发送","K7 已绑定 J42    ·    1 项任务","回执丢失    ·    助手仍在等待",b?"回查 K7 → J42    ·    1 项任务":"新建 K8 → J43    ·    2 项任务"}[s],last&&!b||s==2?Orange:Dark,16);
                break;
            }
            case 7: {
                g.Text(60,82,"人工");g.Bar(106,63,400,"20 分钟",Ice,Blue);
                if(s>0){
                    g.Text(60,146,"辅助");g.Bar(106,127,160,"建议 8",Leaf,Mint,true);
                    g.Bar(266,127,100,"核验 5",Apricot,Orange);
                    g.Bar(366,127,40,"2","#E5DBF8","#7440AA");
                }
                if(last){
                    int x=b?266:406;
                    g.Stroke(x,110,x,180,b?Orange:Mint,3);
                    g.Text(280,210,b?"只算到建议生成，漏掉了后续 7 分钟":"工作完成  ·  15 分钟，净省 5 分钟",b?Orange:Mint);
                }else g.Text(280,208,s==0?"统一终点  ·  工单处理完成":"蓝色为人工基线，紫色为纠错时间",Gray,14);
                break;
            }
        }
        return g.C;
    }
}
}
