using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("奶蛙指针")]
[assembly: AssemblyProduct("奶蛙指针")]
[assembly: AssemblyDescription("奶蛙指针 · 桌面指针伴侣")]
[assembly: AssemblyVersion("1.0.11.0")]
[assembly: AssemblyFileVersion("1.0.11.0")]

namespace Lihua {
    sealed partial class Cat : ApplicationContext {
        readonly Naiwa naiwa=new Naiwa();
        Tile naiwaTile;
        readonly Layer layer,dot;
        Tile marker;
        readonly FollowRig follow=new FollowRig();
        double worldScale=1,previousX,previousY;
        Point activityAnchor;
        readonly Gesture gesture=new Gesture();
        readonly Pursuit pursuit=new Pursuit();
        readonly ReadingSpace reading=new ReadingSpace();
        readonly TextSelection selection=new TextSelection();
        readonly FocusTracker focus;
        FocusTracker.Editor field;
        bool editing,stayOnTab;
        Point onFocus;
        double wheelAccum;
        void HideAll(){ResetTap();ClearClickFeedback();layer.Hide();dot.Hide();}
        void BeginPress(Point pt,double now){
            clickAt=now;clickPoint=pt;
            bool blocked=scene=="resize"||scene=="blocked";
            if(focus!=null){
                focus.ForgetDrag();
                if(blocked||scene=="link")focus.ForgetPress();
                else focus.WatchPress(pt,dpi,overText);
            }
            selection.Begin(pt,now,dpi,TextAtPress,blocked);
            selecting=blocked||selection.TextPress;
            MarkClick(pt,now);
            if(selecting)action="";
            else RequestTap(pt,now,false);
        }
        void EndDrag(double now,Point pt){
            // Raw button-up can precede the next frame even for a real drag.
            if(focus!=null&&clickAt>0&&!selection.Active&&(drag||pt!=clickPoint))
                focus.WatchDrag(clickPoint,pt,true);
            selection.Release(pt,now,dpi);
            if(focus!=null&&clickAt>0)focus.ReleasePress(pt,overText,drag||selection.Active);
            if(clickAt>0&&(selection.Active||drag||Length(pt.X-clickPoint.X,pt.Y-clickPoint.Y)>3*dpi)){
                ClearClickFeedback();
                tapQueued=false;naiwa.CancelSlap();
            }
            drag=selecting=false;clickAt=0;
        }
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly PointerMode pointers=new PointerMode();
        ToolStripMenuItem hidePointerItem,sceneItem,bonesItem;
        bool hidePointer,scenes=true,selecting,overText;
        bool TextAtPress {get{return overText||(editing&&field!=null&&field.Bounds.Contains(clickPoint));}}
        string scene="";
        Point hoverAnchor;
        double hoverSince;
        bool hoverPending,hoverPlaying;
        void SetPointerMode(){
            if(probe)return;
            if(!hidePointer||paused||closing)pointers.Dispose();
            else if(!pointers.Enable(pointerTint)){
                hidePointer=false;
                tray.ShowBalloonTip(2200,"系统指针已保留","没有切换成功，仍可使用奶蛙和自绘指针。",ToolTipIcon.Info);
            }
        }
        readonly int[] sizes={48,72,96,128};
        internal static readonly double[] speeds={.7,1,1.3,1.6,1.8};
        static readonly string[] speedNames={"悠闲","标准","轻快","飞奔","冲刺"};
        const int StandardSpeed=1;
        int speedIndex=StandardSpeed;
        readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"奶蛙指针","settings.ini");
        readonly FrameClock clock;
        ToolStripMenuItem pauseItem,sizeMenu,soundItem,positionItem,speedMenu,wheelItem,shakesItem,dotItem;
        readonly StartupShortcut startup;
        ToolStripMenuItem autoStartItem,laughItem,storeItem;
        int sizeIndex=1;
        bool paused,sound=true,chasing=true,wheels=true,shakes=true,closing,showDot=true;
        bool drag,initial=true;
        string action="";
        double lastTick,x,y,clickAt;
        double dpi=1;
        Point sampled,clickPoint;
        IntPtr monitor;
        Rectangle bounds;
        string lastClip="";
        double Now {get{return watch.Elapsed.TotalMilliseconds;}}
        readonly bool probe;
        public Cat(bool test=false){
            probe=test;
            layer=new Layer(probe);
            dot=new Layer(probe,true);
            string startupFolder=probe?
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"启动测试 "+Guid.NewGuid().ToString("N")):
                Environment.GetFolderPath(Environment.SpecialFolder.Startup,Environment.SpecialFolderOption.DoNotVerify);
            startup=new StartupShortcut(startupFolder,Application.ExecutablePath);
            if(!probe){ReadSettings();focus=new FocusTracker();}
            layer.OnFrame=Tick;layer.OnWake=Reopen;layer.OnExit=Quit;
            if(!probe)layer.Mouse=Input;
            tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.MouseClick+=TrayClick;
            BuildMenu();RefreshMenu();
            tray.Visible=!probe;
            clock=new FrameClock(layer.Handle);
            if(!probe)layer.OnMotion=Motion;
            SetPointerMode();RefreshMenu();
        }
        void ReadSettings(){
            try{
                // The renamed app only reads the previous version's settings.
                // A change in this version is always saved under the new name.
                string path=settings;
                if(!File.Exists(path)){
                    string root=Path.GetDirectoryName(Path.GetDirectoryName(settings));
                    if(String.IsNullOrEmpty(root))return;
                    path=Path.Combine(root,"奶娃指针","settings.ini");
                }
                if(File.Exists(path))ApplySettings(File.ReadAllText(path));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void ApplySettings(string line){
            // This app never consumes a role or a startup character.
            var v=line.Trim().Split(',');
            int n;
            if((v.Length<10||v.Length>13)||v[0]!="v1")return;
            if(int.TryParse(v[1],out n)&&n>=0&&n<sizes.Length)sizeIndex=n;
            if(int.TryParse(v[2],out n)&&n>=0&&n<speeds.Length)speedIndex=n;
            chasing=v[3]=="1";sound=v[4]=="1";wheels=v[5]=="1";shakes=v[6]=="1";
            showDot=v[7]=="1";hidePointer=v[8]=="1";scenes=v[9]=="1";
            clickFeedback=v.Length<11||v[10]!="0";
            ReadColors(v,11);
        }
        string SettingsLine(){
            return string.Join(",","v1",sizeIndex,speedIndex,chasing?1:0,sound?1:0,wheels?1:0,
                shakes?1:0,showDot?1:0,hidePointer?1:0,scenes?1:0,clickFeedback?1:0)+ColorSuffix;
        }
        bool Save(){
            RefreshMenu();
            if(probe)return true;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllText(settings,SettingsLine());
                return true;
            }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
        void ToggleStartup(){
            try{
                startup.SetEnabled(!autoStartItem.Checked);
            }catch(Exception ex){
                if(probe)throw;
                tray.ShowBalloonTip(4000,"未能更改开机自启",ex.Message,ToolTipIcon.Warning);
            }
            RefreshMenu();
        }
        static ToolStripMenuItem Item(ToolStripItemCollection list,string text,Action callback){
            var item=new ToolStripMenuItem(text);
            if(callback!=null)item.Click+=delegate{callback();};
            list.Add(item);return item;
        }
        void BuildMenu(){
            menu.ShowImageMargin=false;menu.ShowCheckMargin=true;
            menu.Font=SystemFonts.MenuFont;
            var items=menu.Items;
            pauseItem=Item(items,"暂时隐藏",delegate{Pause(!paused);});
            // The standard keyboard/high-contrast menu uses a native dialog.
            storeItem=Item(items,"角色商店",delegate{
                MessageBox.Show("奶蛙 · 内置 · 使用中\n\n暂无其他角色。","角色商店",MessageBoxButtons.OK,MessageBoxIcon.Information);
            });
            items.Add(new ToolStripSeparator());
            sizeMenu=Item(items,"大小",null);
            for(int i=0;i<sizes.Length;i++){
                int k=i;
                Item(sizeMenu.DropDownItems,new[]{"迷你","小巧","常规","大号"}[i]+"   "+sizes[i],delegate{
                    sizeIndex=k;initial=true;Save();Pause(false);
                }).Tag=k;
            }
            positionItem=Item(items,"跟随方式",null);
            Item(positionItem.DropDownItems,"自然追赶",delegate{chasing=true;initial=true;Save();});
            Item(positionItem.DropDownItems,"原站跟随",delegate{chasing=false;initial=true;Save();});
            speedMenu=Item(items,"跟随速度",null);
            for(int i=0;i<speeds.Length;i++){
                int k=i;
                string factor=speeds[k].ToString("0.#",System.Globalization.CultureInfo.InvariantCulture);
                Item(speedMenu.DropDownItems,speedNames[k]+"    "+factor+"×",delegate{
                    speedIndex=k;Save();
                }).Tag=k;
            }
            hidePointerItem=Item(items,"隐藏原指针（启用自绘指针）",delegate{
                hidePointer=!hidePointer;SetPointerMode();Save();
            });
            sceneItem=Item(items,"链接、窗口等互动",delegate{scenes=!scenes;CancelHover();scene="";Save();});
            AddColors(items);
            wheelItem=Item(items,"滚轮打滚",delegate{wheels=!wheels;Save();});
            shakesItem=Item(items,"晃动互动",delegate{shakes=!shakes;Save();});
            soundItem=Item(items,"开关音效",delegate{sound=!sound;Save();});
            items.Add(new ToolStripSeparator());
            laughItem=Item(items,"捧腹大笑",delegate{Pause(false);Play("laugh",false);});
            sadItem=Item(items,"委屈",delegate{Pause(false);Play("sad",false);});
            bonesItem=Item(items,"显示实时骨架",delegate{naiwa.Bones=!naiwa.Bones;initial=true;RefreshMenu();});
            tricks=Item(items,"表演动作",null);
            string[] names={"挥左手","挥右手","举双手","打滚","扭一扭","转圈","伸懒腰","打盹","睡醒","加载","敲键盘","点链接","伸手拉伸","摇摇头"};
            string[] acts={"left","right","both","roll","purr","spin","stretch","sleep","wake","load","type","link","resize","blocked"};
            for(int i=0;i<names.Length;i++){
                string name=acts[i];
                var actionItem=Item(tricks.DropDownItems,names[i],delegate{Pause(false);Play(name,false);});
                actionItem.Tag=names[i];actionItem.Name="perform."+name;
            }
            items.Add(new ToolStripSeparator());
            autoStartItem=Item(items,"开机自启",ToggleStartup);
            items.Add(new ToolStripSeparator());
            exitItem=Item(items,"退出奶蛙指针",Quit);
            menu.Opening+=delegate{BeforeMenu();};
            menu.Closed+=delegate{initial=true;};
        }
        void RefreshMenu(){
            pauseItem.Text=paused?"恢复跟随":"暂时隐藏";
            tray.Text="奶蛙指针"+(paused?"（已隐藏）":"")+"\n左键显示或隐藏，右键设置";
            sizeMenu.Text="大小    "+sizes[sizeIndex];
            foreach(ToolStripMenuItem i in sizeMenu.DropDownItems)i.Checked=((int)i.Tag==sizeIndex);
            speedMenu.Text="跟随速度    "+speedNames[speedIndex];
            foreach(ToolStripMenuItem i in speedMenu.DropDownItems)i.Checked=(int)i.Tag==speedIndex;
            var status=startup.Read();
            autoStartItem.Checked=status==StartupShortcut.Status.On;
            autoStartItem.Text=status==StartupShortcut.Status.Moved?"开机自启（点击更新路径）":
                status==StartupShortcut.Status.Conflict?"开机自启（同名项冲突）":
                status==StartupShortcut.Status.Unavailable?"开机自启（无法访问）":"开机自启";
            bonesItem.Checked=naiwa.Bones;
            hidePointerItem.Checked=hidePointer;sceneItem.Checked=scenes;
            ((ToolStripMenuItem)positionItem.DropDownItems[0]).Checked=chasing;
            ((ToolStripMenuItem)positionItem.DropDownItems[1]).Checked=!chasing;
            soundItem.Checked=sound;wheelItem.Checked=wheels;shakesItem.Checked=shakes;
            RefreshColors();
        }
        void Pause(bool value){
            if(paused==value)return;
            if(focus!=null){focus.Paused=value;focus.ForgetPress();}
            paused=value;
            if(!probe)layer.Listen(!value);
            clock.Rate=value?0:FrameClock.DisplayRate;initial=true;
            if(value){HideAll();wheelAccum=0;clickAt=0;}
            selection.Reset();reading.Reset();
            action=scene="";drag=selecting=overText=false;SetPointerMode();RefreshMenu();
        }
        void Reopen(){
            if(DialOpen)dial.Cancel();
            Pause(false);initial=true;Play("both",false);
            tray.ShowBalloonTip(2400,"奶蛙指针正在运行","右键点击托盘里的奶蛙，可以调整跟随速度和大小、播放动作或退出。",ToolTipIcon.Info);
        }
        void Play(string name,bool reverse){
            action=name;clock.Rate=FrameClock.DisplayRate;
        }
        void Input(int flags,int wheel){
            // WM_INPUT may be processed after the cursor has already moved.
            // GetMessagePos is signed on monitors left or above the primary.
            int packed=Native.GetMessagePos();
            Point at=new Point(unchecked((short)packed),packed>>16);
            // A tray activation can be denied foreground focus. Also dismiss
            // on a real outside press in that case, without eating that press.
            if(DialOpen){
                if((flags&21)!=0&&!dial.View.Closing&&Native.WindowFromPoint(at)!=dial.Handle)dial.Cancel();
                return;
            }
            if(closureOrHidden())return;
            double now=Now;
            if((flags&2)!=0)EndDrag(now,at);
            if((flags&21)!=0&&!drag&&!selecting){
                var cursor=new Native.CursorInfo {Size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.CursorInfo))};
                if(Native.GetCursorInfo(ref cursor))SetScene(PointerMode.Scene(pointers.Role(cursor.Cursor)),now);
            }
            if((flags&1)!=0&&clickAt==0){
                BeginPress(at,now);
            }
            else if((flags&20)!=0)AuxiliaryPress(at,now,(flags&4)!=0);
            else if(wheels&&!selection.Active&&(flags&0x400)!=0){wheelAccum-=wheel;clock.Rate=FrameClock.DisplayRate;}
        }
        bool closureOrHidden(){return closing||paused||menu.Visible||DialOpen;}
        static double Length(double a,double b){return Math.Sqrt(a*a+b*b);}
        bool hiddenPointer,havePointer;
        Point lastPointer;
        void SuspendTracking(){
            HideAll();clock.Rate=12;initial=true;clickAt=0;
            drag=selecting=overText=havePointer=hiddenPointer=editing=false;scene="";field=null;
            reading.Reset();selection.Reset();
            if(focus!=null){focus.ForgetDrag();focus.ForgetPress();}
        }
        bool EditorAtPointer(FocusTracker.Editor current,Point pt){
            if(current==null){field=null;return false;}
            if(current.Press!=null){
                // Never transfer a delayed click result to the new pointer
                // location. Keyboard navigation keeps its own rules below.
                var hit=current.Bounds;
                hit.Inflate((int)(8*dpi),(int)(8*dpi));
                if(!hit.Contains(pt)){
                    if(focus!=null)focus.ForgetPress();
                    field=null;return false;
                }
                field=current;stayOnTab=false;return true;
            }
            // A keyboard focus change can happen while the mouse is still
            // elsewhere. Allow the sidestep, then resume normal tracking
            // when the user moves out to work elsewhere without blurring.
            var rect=current.Bounds;
            if(field==null||field.Focus!=current.Focus||field.Foreground!=current.Foreground||
               (!rect.IsEmpty&&!rect.IntersectsWith(field.Bounds))){
                onFocus=pt;stayOnTab=true;
            }
            field=current;
            if(stayOnTab&&Length(pt.X-onFocus.X,pt.Y-onFocus.Y)>8*dpi)stayOnTab=false;
            if(stayOnTab||rect.IsEmpty)return true;
            rect.Inflate((int)(8*dpi),(int)(8*dpi));
            return rect.Contains(pt);
        }
        void Tick(){
            clock.Received();
            if(DialOpen){
                bool animating=dial.Frame();
                if(DialOpen)clock.Rate=animating?FrameClock.DisplayRate:12;
                return;
            }
            if(closureOrHidden()){HideAll();return;}
            var info=new Native.CursorInfo {Size=System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.CursorInfo))};
            var current=focus==null?null:focus.Current;
            if(!Native.GetCursorInfo(ref info)){
                // An unavailable sample is not a request to reset the rig.
                if(havePointer&&(overText||reading.Active||selection.Active||current!=null))
                    ProcessPointer(lastPointer,Now,false,"",(Control.MouseButtons&MouseButtons.Left)!=0,EditorAtPointer(current,lastPointer));
                else SuspendTracking();
                return;
            }
            if((info.Flags&2)!=0){SuspendTracking();return;}
            if(hidePointer&&!pointers.Active){pointers.Dispose();hidePointer=false;Save();}
            int role=pointers.Role(info.Cursor);
            nativeDetail=PointerMode.NeedsNativeSpace(role);
            string kind=PointerMode.Scene(role);
            bool shown=(info.Flags&1)!=0&&info.Cursor!=IntPtr.Zero;
            bool focused=EditorAtPointer(current,!shown&&havePointer?lastPointer:info.Point);
            ProcessPointer(info.Point,Now,shown,kind,(Control.MouseButtons&MouseButtons.Left)!=0,focused);
        }
        void ProcessPointer(Point pt,double now,bool shown,string kind,bool held,bool focused){
            editing=focused;
            if(initial){hiddenPointer=false;havePointer=false;}
            if(!shown){
                bool text=overText||reading.Active||selection.Active||kind=="text"||focused||field!=null;
                // An I-beam can turn into a null handle while typing. Keep
                // the last visible anchor, even if hidden samples jump to (0,0).
                bool stationary=havePointer&&Length(pt.X-lastPointer.X,pt.Y-lastPointer.Y)<=3*dpi;
                if(!text&&(!stationary||drag)){SuspendTracking();return;}
                if(!havePointer){lastPointer=pt;havePointer=true;}
                hiddenPointer=true;
                if(text)SetScene("text",now);
                if(!held&&clickAt>0)EndDrag(now,lastPointer);
                Track(lastPointer,now,false);
                return;
            }
            lastPointer=pt;havePointer=true;hiddenPointer=false;
            // Touchpads may omit a button transition. Reconcile just the
            // left button and leave native text selection untouched.
            if(!drag&&!selecting)SetScene(kind,now);
            if(focus!=null&&kind=="text"&&!drag)focus.LateBeam(pt);
            if(held&&clickAt==0)BeginPress(pt,now);
            if(held){
                bool inField=editing&&field!=null&&field.Bounds.Contains(clickPoint);
                selection.ObservePointer(pt,now,dpi,kind=="text",inField);
                if(focus!=null&&!selecting&&(drag||pt!=clickPoint))
                    focus.WatchDrag(clickPoint,pt,false);
                if(selection.TextPress){selecting=true;action="";}
            }
            if(!held&&clickAt>0)EndDrag(now,pt);
            if(!held&&kind=="text")selection.InlineDrag(pt,now,dpi,true,Rectangle.Empty);
            Track(pt,now,kind=="load");
        }
        void SetScene(string kind,double now){
            // Hit testing and text selection need the native cursor role
            // immediately. Only the associated animation waits for a dwell.
            overText=kind=="text";
            if(overText)kind="";
            if(kind==scene)return;
            CancelHover();
            scene=kind;
            if(!scenes||kind==""||kind=="load")return;
            if(kind=="link"&&(naiwa.Name=="laugh"||naiwa.Name=="sad"))return;
            hoverAnchor=lastPointer;hoverSince=now;hoverPending=true;
        }
        void CancelHover(){
            if(hoverPlaying)naiwa.Hover("");
            hoverPlaying=hoverPending=false;
        }
        void UpdateHover(Point pt,double now,bool blocked){
            if(!hoverPending&&!hoverPlaying)return;
            if(blocked||!scenes||scene==""||hiddenPointer||selecting||naiwa.Slapping){
                CancelHover();return;
            }
            if(!hoverPending)return;
            if(Length(pt.X-hoverAnchor.X,pt.Y-hoverAnchor.Y)>5*dpi){
                hoverAnchor=pt;hoverSince=now;
            }
            if(now-hoverSince<105)return;
            // One performance per visit. Do not replace a manual performance
            // if the cursor changes shape underneath a stationary pointer.
            hoverPending=false;
            if(lastClip!=""&&lastClip!="idle"&&lastClip!="walk"&&lastClip!="run")return;
            naiwa.Hover(scene);
            hoverPlaying=true;
        }
        static P3 Ground(double x,double y,double scale){return new P3(x/scale,0,y/(scale*FollowRig.Sin));}
        void Capture(Point pt,double now){
            if(pt==sampled)return;
            sampled=pt;
            follow.Sample(Ground(pt.X,pt.Y,worldScale),now,worldScale);
        }
        void Motion(){
            if(closureOrHidden())return;
            clock.Motion();
            if(initial||hiddenPointer||chasing||editing||reading.Active||reading.Returning||
               overText||selecting||selection.Active)return;
            var pt=Cursor.Position;
            if(bounds.Contains(pt))Capture(pt,Now);
        }
        void Track(Point pt,double now,bool busy){
            double dt=Math.Min(.05,Math.Max(.0001,(now-lastTick)*.001));lastTick=now;
            if(initial){pursuit.Reset(new V(pt.X,pt.Y));reading.Reset();}
            Point cursor=chasing?Point.Round(pursuit.Position.Pt):pt;
            var screen=Native.MonitorFromPoint(cursor,2);
            if(screen!=monitor||initial){
                monitor=screen;bounds=chasing?SystemInformation.VirtualScreen:Screen.FromPoint(cursor).Bounds;
                uint a,b;double old=dpi;
                dpi=Native.GetDpiForMonitor(screen,0,out a,out b)==0?Math.Max(1,Math.Min(3,a/96.0)):1;
                clock.SetMonitor(screen);
                if(old!=dpi)initial=true;
            }
            int h=(int)Math.Round(sizes[sizeIndex]*dpi);
            double k=h/180.0,scale=k*Skeleton.Unit;
            worldScale=scale;
            bool first=initial;
            if(first){
                initial=false;lastClip="";gesture.Reset();
                sampled=activityAnchor=pt;
                P3 target=Ground(cursor.X,cursor.Y,scale);
                follow.Reset(target,-Math.PI/4,now);
                lunge=fromLunge=recoil=new V();naiwa.Reset(follow.Yaw);
                follow.Sample(target,now,scale);
            }
            if(focus==null)selection.Update(pt,now,dpi,Rectangle.Empty);
            else selection.UpdateFromDocument(pt,now,dpi,focus.Highlight);
            if(selection.Active){
                // Reclassify a custom-cursor drag if the application confirms a selection.
                drag=false;selecting=clickAt>0;action="";wheelAccum=0;
            }
            if(clickAt>0&&!drag&&!selecting&&Length(pt.X-clickPoint.X,pt.Y-clickPoint.Y)>3*dpi){
                drag=true;action="";
            }
            V destination=reading.Update(pt,h,dpi,now,editing,drag,pursuit.Position,selection.Bounds);
            // Only scale pursuit. Keep the pointer, animation clock, and
            // motion of stepping aside for text in real time.
            double pace=reading.Active?1:speeds[speedIndex];
            follow.Pace=pace;
            if(chasing||reading.Active||reading.Returning){
                var old=pursuit.Position;
                pursuit.Advance(destination,dt*pace,dpi,drag,reading.Active,selection.Active);
                V position=pursuit.Position;
                if(position.X!=old.X||position.Y!=old.Y)
                    follow.Sample(Ground(position.X,position.Y,scale),now,scale);
                if(reading.Returning&&!pursuit.Running){
                    reading.Arrived();
                    if(!chasing){
                        pursuit.Reset(new V(pt.X,pt.Y));sampled=pt;
                        follow.Sample(Ground(pt.X,pt.Y,scale),now,scale);
                    }
                }
            }else{
                Capture(pt,now);
                pursuit.Reset(new V(pt.X,pt.Y));
            }
            // Only pointer motion and real interactions interrupt the idle
            // performance. A stationary hover over a link must not loop it.
            busy=busy&&scenes&&!selection.Active;
            bool moved=Length(pt.X-activityAnchor.X,pt.Y-activityAnchor.Y)>2*dpi;
            if(moved)activityAnchor=pt;
            bool active=moved||drag||clickAt>0||tapQueued||editing||reading.Active||selection.Active||busy;
            UpdateHover(pt,now,drag||clickAt>0||tapQueued||editing||reading.Active||
                        selection.Active||busy||action!=""||wheelAccum!=0);
            if(action!=""){naiwa.Trigger(action);action="";}
            if(wheelAccum!=0){naiwa.Scroll(wheelAccum);wheelAccum=0;}
            string shake=gesture.Sample(pt.X/dpi,pt.Y/dpi,now,!shakes||drag||selecting||reading.Active||scene!="",naiwa.Name);
            if(shake!="")naiwa.Trigger(shake);
            follow.Aim.Prepare(pt,h,dpi,false,!reading.Active&&!selection.Active);
            follow.Advance(dt,now,false,drag,null);
            x=follow.Root.X*scale;y=follow.Root.Z*FollowRig.Sin*scale-59*k;
            double drawX=Math.Max(bounds.Left+.58*h,Math.Min(bounds.Right-.58*h,x));
            double drawY=Math.Max(bounds.Top+.68*h,Math.Min(bounds.Bottom-.5*h,y));
            int px=(int)Math.Round(drawX),py=(int)Math.Round(drawY);
            double dx=first?0:drawX-previousX,dy=first?0:drawY-previousY;
            previousX=drawX;previousY=drawY;
            bool avoiding=reading.Active||selection.Active;
            PrepareTap(pt,now,drawX,drawY,h,drag||busy||avoiding);
            bool aside=!drag&&!reading.Returning&&!overText&&!naiwa.Slapping&&!tapQueued&&follow.Aim.Sidestep;
            naiwaTile=naiwa.Draw(h,drawX-px,drawY-py,dt,follow.Yaw,dx,dy,active,drag,
                avoiding?"avoid":busy?"load":aside?"aside":"");
            PlaceTap(ref px,ref py,dt);
            lastClip=naiwa.Name;
            impactPet=new Point(px,py);impactPetHeight=h;
            DrawClickFeedback(now);
            if(probe)return;
            layer.Present(naiwaTile,px,py,255,null,true);
            if(showDot&&!hidePointer&&!nativeDetail&&!overText&&!selection.Active&&!hiddenPointer){
                int radius=(int)Math.Round(7*dpi);
                if(marker==null||marker.X!=radius){dot.Hide();if(marker!=null)marker.Dispose();marker=Tile.Dot(radius,pointerTint);}
                dot.Present(marker,pt.X,pt.Y,255);
            }else dot.Hide();
            clock.Rate=lastClip=="sleep"&&!pursuit.Running&&!reading.Returning?30:FrameClock.DisplayRate;
        }
        void Quit(){
            if(closing)return;
            closing=true;pointers.Dispose();tray.Visible=false;ExitThread();
        }
        bool disposed;
        protected override void Dispose(bool disposing){
            // WinForms also disposes its ApplicationContext when the message
            // loop ends. The outer using may subsequently dispose it again.
            if(disposed)return;
            if(disposing){
                disposed=closing=true;
                if(dial!=null)dial.Dispose();
                if(focus!=null)focus.Dispose();
                pointers.Dispose();clock.Dispose();dot.Dispose();DisposeClickFeedback();
                if(marker!=null)marker.Dispose();
                layer.Dispose();tray.Visible=false;tray.Dispose();menu.Dispose();
                if(switchTones!=null)switchTones.Dispose();
                naiwa.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
