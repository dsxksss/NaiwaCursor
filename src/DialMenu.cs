using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Lihua {
    // The radial view and the standard keyboard/high-contrast menu share a
    // single set of commands, including enabled state and persisted choices.
    internal sealed class DialEntry {
        internal readonly string Label;
        readonly string title,detail;
        internal bool IsToggle;
        internal string Performance;
        internal Func<ColorBloom> Palette;
        internal Func<Color> Swatch;
        internal bool JoinedStart,JoinedEnd;
        internal Func<string> LiveDetail;
        internal string Title {get{return title;}}
        internal string Hint {get{return LiveDetail==null?detail:LiveDetail();}}
        internal string Detail {get{return Hint??(Checked?"已开启":"已关闭");}}
        internal readonly ToolStripMenuItem Command;
        internal readonly DialEntry[] Children;
        // Relative angles around the parent axis. Drawing, hit testing and
        // the sliding highlight all use these same boundaries.
        internal readonly double[] FanEdges;
        internal readonly double FanSpan;
        internal double FanAngle(double index){
            int i=Math.Max(0,Math.Min(Children.Length-1,(int)Math.Floor(index)));
            return FanEdges[i]+(FanEdges[i+1]-FanEdges[i])*(index-i);
        }
        internal DialEntry(string label,string title,string detail,ToolStripMenuItem command,params DialEntry[] children){
            Label=label;this.title=title;this.detail=detail;Command=command;Children=children;
            if(command!=null&&command.Name.StartsWith("perform.",StringComparison.Ordinal))
                Performance=command.Name.Substring(8);
            int n=children.Length;
            if(n==0)return;
            FanEdges=new double[n+1];
            // A 14 px four-character caption needs 56 px plus gutters,
            // padding and the loss of width near the inner arc.
            double minimum=0;
            for(int i=0;i<n;i++){
                string name=children[i].Label;
                // A colour target and its switch are two separately actionable
                // halves of a single control, with one narrow internal rule.
                if(i>0&&children[i].Swatch!=null&&children[i-1].IsToggle){
                    children[i-1].JoinedEnd=true;
                    children[i].JoinedStart=true;
                }
                double width=children[i].JoinedStart?12:name.Length>=4&&!Char.IsDigit(name[0])?24:18;
                FanEdges[i+1]=width;minimum+=width;
            }
            FanSpan=Math.Max(minimum,n==1?29:n==3?83:n==4?92:100);
            FanEdges[0]=-FanSpan/2;
            for(int i=1;i<=n;i++)FanEdges[i]+=FanEdges[i-1]+(FanSpan-minimum)/n;
        }
        internal bool Enabled {get{return Command==null||Command.Enabled;}}
        internal bool Checked {get{return Command!=null&&Command.Checked;}}
    }

    sealed partial class Cat {
        TrayDial dial;
        ToolStripMenuItem tricks,exitItem,sadItem;
        bool DialOpen {get{return dial!=null&&dial.Visible;}}
        static ToolStripMenuItem Child(ToolStripMenuItem parent,int index){
            return (ToolStripMenuItem)parent.DropDownItems[index];
        }
        DialEntry Switch(string label,string title,ToolStripMenuItem item){
            return new DialEntry(label,title,"",item){IsToggle=true,LiveDetail=delegate{
                if(!item.Enabled)return "隐藏原指针时常开";
                if(item==autoStartItem&&item.Text.Contains("（"))return item.Text.Split('（')[1].TrimEnd('）');
                return null;
            }};
        }
        static string Factor(int k){
            return speeds[k].ToString("0.#",CultureInfo.InvariantCulture)+"×";
        }
        DialEntry Acts(string label,int first,int count){
            var entries=new DialEntry[count];
            for(int i=0;i<count;i++){
                var item=Child(tricks,first+i);
                string detail="奶蛙 · 表演动作";
                if(first+i==7)detail="闭眼小憩";
                if(first+i==8)detail="睁眼醒来";
                entries[i]=new DialEntry(item.Text,item.Text,detail,item);
            }
            return new DialEntry(label,label,"点击展开动作",null,entries);
        }
        internal DialEntry[] Commands(){
            var scale=new DialEntry[sizes.Length];
            for(int i=0;i<scale.Length;i++){
                var cmd=Child(sizeMenu,i);
                scale[i]=new DialEntry(sizes[i].ToString(),sizes[i]+" px",cmd.Text.Split(' ')[0]+(cmd.Checked?" · 当前":""),cmd);
            }
            var pace=new DialEntry[speeds.Length];
            for(int i=0;i<pace.Length;i++){
                var cmd=Child(speedMenu,i);
                pace[i]=new DialEntry(Factor(i),Factor(i),speedNames[i]+(cmd.Checked?" · 当前":""),cmd);
            }
            return new[]{
                new DialEntry("招呼","打招呼","大笑和挥手",null,
                    new DialEntry("捧腹大笑","捧腹大笑","点击播放",laughItem){Performance="laugh"},
                    new DialEntry("挥左手","挥左手","奶蛙 · 打招呼",Child(tricks,0)),
                    new DialEntry("挥右手","挥右手","奶蛙 · 打招呼",Child(tricks,1)),
                    new DialEntry("举双手","举双手","奶蛙 · 打招呼",Child(tricks,2))),
                new DialEntry("大小",sizes[sizeIndex]+" px","指针大小",null,scale),
                new DialEntry("速度",Factor(speedIndex),speedNames[speedIndex]+" · 跟随速度",null,pace),
                new DialEntry("跟随",chasing?"自然追赶":"原站跟随","跟随方式与指针",null,
                    new DialEntry("追赶","自然追赶","从原处追上鼠标",Child(positionItem,0)),
                    new DialEntry("原站","原站跟随","沿用原站跟随方式",Child(positionItem,1)),
                    Switch("隐藏指针","隐藏原指针",hidePointerItem),
                    Switch("自绘指针","自绘指针",dotItem),
                    new DialEntry("颜色","指针颜色",null,colorItem){
                        Palette=MakeColors,Swatch=()=>pointerTint.IsEmpty?ColorBloom.PointerDefault:pointerTint,
                        LiveDetail=()=>colorItem.Enabled?TintLabel:"先开启自绘指针"},
                    Switch("点击反馈","点击反馈",clickFeedbackItem),
                    new DialEntry("反馈色","反馈颜色",null,feedbackColorItem){
                        Palette=MakeFeedbackColors,Swatch=()=>feedbackTint.IsEmpty?ImpactFan.DefaultTint:feedbackTint,
                        LiveDetail=()=>feedbackColorItem.Enabled?FeedbackTintLabel:"先开启点击反馈"}),
                new DialEntry("互动","互动","手势与音效",null,
                    Switch("滚轮","滚轮打滚",wheelItem),Switch("晃动","晃动互动",shakesItem),
                    Switch("窗口","窗口互动",sceneItem),Switch("音效","开关音效",soundItem)),
                new DialEntry("表演","表演","点击动作 · 圆心播放",null,
                    new DialEntry("捧腹大笑","捧腹大笑","点击播放",laughItem){Performance="laugh"},
                    new DialEntry("委屈","委屈","点击播放",sadItem){Performance="sad"},
                    new DialEntry("打滚","打滚","翻个跟头",Child(tricks,3)),
                    Acts("日常",4,5),Acts("情景",9,5)),
                new DialEntry("开机","开机自启","",null,Switch("自启","开机自启",autoStartItem)){
                    LiveDetail=()=>autoStartItem.Checked?"登录后自动运行":"登录后不自动运行"},
                new DialEntry(availableUpdate!=null?"有更新":"管理","管理",paused?"奶蛙已隐藏":"奶蛙指针 v"+InstalledVersion,null,
                    new DialEntry(paused?"恢复":"隐藏",pauseItem.Text,"左键托盘也可切换",pauseItem),
                    Switch("骨架","实时骨架",bonesItem),
                    new DialEntry(availableUpdate==null?"检查更新":"立即更新",updateItem.Text,UpdateDetail(),updateItem),
                    Switch("自动检查","自动检查更新",autoUpdateItem),
                    new DialEntry("退出","退出","关闭奶蛙指针",exitItem))
            };
        }
        void BeforeMenu(){
            HideAll();EndDrag(Now,lastPointer);selection.Reset();reading.Reset();action=scene="";wheelAccum=0;
            RefreshMenu();
        }
        void TrayClick(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Left){if(DialOpen)dial.Cancel();Pause(!paused);return;}
            if(e.Button!=MouseButtons.Right||closing)return;
            if(DialOpen){dial.Cancel();return;}
            var at=Cursor.Position;
            if(SystemInformation.HighContrast||(Control.ModifierKeys&Keys.Shift)!=0){
                menu.Show(at,ToolStripDropDownDirection.AboveLeft);
                return;
            }
            OpenDial(at);
        }
        void OpenDial(Point at){
            BeforeMenu();
            PrepareDial();
            clock.SetMonitor(Native.MonitorFromPoint(at,2));
            clock.Rate=FrameClock.DisplayRate;
            if(paused&&!probe)layer.Listen(true);
            try{
                dial.Open(at,Commands(),paused?"已隐藏":sizes[sizeIndex]+" px   ·   "+Factor(speedIndex));
            }catch(System.ComponentModel.Win32Exception){
                // A desktop without layered windows can still show the list.
                dial.Dispose();dial=null;AfterDial(null);
                menu.Show(at,ToolStripDropDownDirection.AboveLeft);
            }
        }
        void AfterDial(ToolStripMenuItem command){
            if(closing)return;
            if(paused)layer.Listen(false);
            initial=true;clock.Rate=paused?0:FrameClock.DisplayRate;
            if(command!=null&&command.Enabled)command.PerformClick();
        }
    }
}
