using System;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Lihua {
    // Focus is independent of the cursor. In particular, a page can show
    // an I-beam with no editor, and a focused edit can hide the cursor.
    internal sealed class FocusTracker : IDisposable {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int GetClassName(IntPtr hwnd,StringBuilder name,int count);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Edges rect);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint which);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref CaretInfo info);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point pt);
        [StructLayout(LayoutKind.Sequential)] struct Edges {internal int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential)] struct CaretInfo {
            internal int Size,Flags;
            internal IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;
            internal Edges Rect;
        }

        internal sealed class Editor {
            internal readonly IntPtr Foreground,Focus;
            internal readonly Rectangle Bounds;
            internal readonly long Time=Stopwatch.GetTimestamp();
            internal readonly TextHighlight Selection;
            internal readonly DragSample Drag;
            internal readonly PressSample Press;
            internal Editor(IntPtr foreground,IntPtr focus,Rectangle bounds){
                Foreground=foreground;Focus=focus;Bounds=bounds;
            }
            internal Editor(IntPtr foreground,IntPtr focus,TextHighlight selection,DragSample drag)
                :this(foreground,focus,selection.Bounds){Selection=selection;Drag=drag;}
            internal Editor(PressSample click,IntPtr focus,Rectangle bounds)
                :this(click.Window,focus,bounds){Press=click;}
        }

        readonly Thread worker;
        volatile bool stopped;
        internal volatile bool Paused;
        volatile Editor latest,highlight;
        // Immutable snapshots only. UIA is never invoked from the animation thread.
        internal sealed class DragSample {
            internal readonly Point Start,End;
            internal readonly object Gesture;
            internal readonly IntPtr Window=Native.GetForegroundWindow();
            internal readonly long Stamp=Stopwatch.GetTimestamp();
            internal DragSample(Point start,Point end,DragSample old){
                Start=start;End=end;
                Gesture=old!=null&&old.Window==Window&&old.Start==start?old.Gesture:new object();
            }
        }
        volatile DragSample sample;
        readonly object wake=new object();
        // Window activation and keyboard focus may both follow the raw press.
        // Bind to the window under the click, not the previously active one.
        internal sealed class PressSample {
            internal readonly IntPtr Window;
            internal readonly Point Point;
            internal readonly double Dpi;
            internal readonly bool Beam,Released;
            internal readonly long Stamp=Stopwatch.GetTimestamp();
            internal PressSample(IntPtr window,Point point,double dpi,bool beam,bool released){
                Window=window;Point=point;Dpi=dpi;Beam=beam;Released=released;
            }
        }
        volatile PressSample press;
        void SetPress(PressSample value){
            press=value;
            lock(wake)Monitor.Pulse(wake);
        }
        internal void ForgetPress(){if(press!=null)SetPress(null);}
        internal void WatchPress(Point point,double dpi,bool beam){
            IntPtr window=GetAncestor(Native.WindowFromPoint(point),2);
            SetPress(window==IntPtr.Zero?null:new PressSample(window,point,dpi,beam,false));
        }
        internal void ReleasePress(Point point,bool beam,bool dragged){
            var p=press;
            if(p==null)return;
            double dx=point.X-p.Point.X,dy=point.Y-p.Point.Y;
            if(dragged||dx*dx+dy*dy>9*p.Dpi*p.Dpi){ForgetPress();return;}
            SetPress(new PressSample(p.Window,p.Point,p.Dpi,p.Beam||beam,true));
        }
        internal void LateBeam(Point point){
            // Activating a window can change the cursor on the next frame,
            // after raw button-up. Never infer a click from hovering alone.
            var p=press;
            if(p==null||p.Beam||Stopwatch.GetTimestamp()-p.Stamp>Stopwatch.Frequency/5)return;
            double dx=point.X-p.Point.X,dy=point.Y-p.Point.Y;
            if(dx*dx+dy*dy<=9*p.Dpi*p.Dpi)SetPress(new PressSample(p.Window,p.Point,p.Dpi,true,p.Released));
        }
        internal void WatchDrag(Point start,Point end,bool released){
            var old=sample;
            if(!released&&old!=null&&old.Start==start&&Stopwatch.GetTimestamp()-old.Stamp<Stopwatch.Frequency/25)return;
            sample=new DragSample(start,end,old);
            if(released||old==null)lock(wake)Monitor.Pulse(wake);
        }
        internal void ForgetDrag(){sample=null;}
        public FocusTracker(){
            worker=new Thread(Poll){IsBackground=true,Name="Editor focus"};
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
        }
        Editor Valid(Editor result,long lifespan){
            if(result==null||Paused||stopped||Stopwatch.GetTimestamp()-result.Time>lifespan||
               (result.Press!=null&&result.Press!=press)||
               result.Foreground!=Native.GetForegroundWindow()||result.Focus!=Native.FocusedWindow())return null;
            return result;
        }
        internal Editor Current {get{return Valid(latest,Stopwatch.Frequency);}}
        internal TextHighlight Highlight {
            get{
                var visible=Valid(highlight,Stopwatch.Frequency/2);
                if(visible==null)return new TextHighlight();
                var result=visible.Selection;
                var current=sample;
                if(current==null||visible.Drag==null||visible.Drag.Gesture!=current.Gesture){
                    result.Run=Rectangle.Empty;
                    result.CaretOnly=false;
                }
                return result;
            }
        }
        internal bool Editing {get{return Current!=null;}}

        static bool StandardEdit(IntPtr hwnd){
            var name=new StringBuilder(128);
            if(GetClassName(hwnd,name,name.Capacity)==0)return false;
            string cls=name.ToString().ToUpperInvariant();
            // WinForms registers window classes such as WindowsForms10.EDIT.app...
            if(cls.StartsWith("WINDOWSFORMS",StringComparison.Ordinal)){
                int first=cls.IndexOf('.'),last=cls.IndexOf('.',first+1);
                if(first>=0&&last>first)cls=cls.Substring(first+1,last-first-1);
            }
            return cls=="EDIT"||cls.StartsWith("RICHEDIT",StringComparison.Ordinal);
        }
        static readonly TextPatternRange[] NoRanges=new TextPatternRange[0];
        static TextPatternRange[] Selection(AutomationElement element){
            if(element.Current.IsPassword)return NoRanges;
            object pattern;
            if(!element.TryGetCurrentPattern(TextPattern.Pattern,out pattern))return NoRanges;
            return ((TextPattern)pattern).GetSelection()??NoRanges;
        }
        static bool Writable(AutomationElement element,out AutomationElement text,out TextPatternRange[] ranges){
            text=null;ranges=null;
            if(element==null)return false;
            var info=element.Current;
            var type=info.ControlType;
            // Chromium exposes a contenteditable region as a Group. Accept
            // it only with a writable text selection, never by its role alone.
            bool group=type==ControlType.Group;
            bool editor=type==ControlType.Edit||type==ControlType.Document||group;
            if((!editor&&type!=ControlType.Text)||!info.IsEnabled||!info.HasKeyboardFocus)return false;
            // Read-only documents can still contain a visible selection.
            text=element;
            if(!editor)return false;
            // Request the read-only status only. Never request the value,
            // the name, selection text, keyboard events or document text.
            object flag=element.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true);
            if(object.Equals(flag,true))return false;
            if(!group&&object.Equals(flag,false))return true;
            ranges=Selection(element);
            return ranges.Length==1&&
                object.Equals(ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute),false);
        }
        static TextHighlight VisibleSelection(AutomationElement text,TextPatternRange[] ranges,IntPtr foreground){
            var result=new TextHighlight();
            if(text==null||text.Current.IsOffscreen)return result;
            if(ranges==null)ranges=Selection(text);
            Edges window;
            if(ranges.Length==0||!GetWindowRect(foreground,out window))return result;
            Rectangle clip=Rectangle.Intersect(System.Windows.Forms.SystemInformation.VirtualScreen,
                Rectangle.FromLTRB(window.L,window.T,window.R,window.B));
            if(clip.Width<=0||clip.Height<=0)return result;
            for(int i=0;i<Math.Min(4,ranges.Length);i++){
                var range=ranges[i];
                if(range==null)continue;
                if(range.CompareEndpoints(TextPatternRangeEndpoint.Start,range,TextPatternRangeEndpoint.End)>=0){
                    if(ranges.Length==1)result.CaretOnly=true;
                    continue;
                }
                var rects=range.GetBoundingRectangles();
                if(rects==null)continue;
                // Include both ends even with a long multi-line selection.
                int count=Math.Min(32,rects.Length);
                for(int j=0;j<count;j++){
                    var r=rects[count==1?0:(int)((long)j*(rects.Length-1)/(count-1))];
                    if(r.IsEmpty||!(r.Width>0&&r.Height>0&&r.Width<100000&&r.Height<100000))continue;
                    double left=Math.Max(r.Left,clip.Left),right=Math.Min(r.Right,clip.Right);
                    double top=Math.Max(r.Top,clip.Top),bottom=Math.Min(r.Bottom,clip.Bottom);
                    if(!(left<right&&top<bottom))continue;
                    var part=Rectangle.FromLTRB((int)Math.Floor(left),(int)Math.Floor(top),
                        (int)Math.Ceiling(right),(int)Math.Ceiling(bottom));
                    result.Include(part);
                }
            }
            return result;
        }
        // A browser or Electron view may keep keyboard focus on an unrelated
        // container. Locate the document under the drag instead. Only request
        // non-empty selection geometry, never a control value or range text.
        // A reply can be nested under many layout groups. Skip them inside
        // UIA instead of making cross-process calls for every single group.
        static readonly TreeWalker textParents=new TreeWalker(new OrCondition(
            new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty,true),
            new PropertyCondition(AutomationElement.IsPasswordProperty,true),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Hyperlink),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window)));
        static TextHighlight SelectionAt(Point point,IntPtr window){
            var hit=new TextHighlight();
            if(window==IntPtr.Zero||GetAncestor(Native.WindowFromPoint(point),2)!=window)return hit;
            var node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
            for(int level=0;node!=null&&level<16;level++){
                var info=node.Current;
                var role=info.ControlType;
                if(info.IsPassword)return new TextHighlight();
                if(role==ControlType.Window)break;
                if(role==ControlType.Button||role==ControlType.Hyperlink)hit.Run=Rectangle.Empty;
                if(level==0&&role==ControlType.Text&&!info.IsOffscreen){
                    var r=info.BoundingRectangle;
                    if(!r.IsEmpty&&r.Width>0&&r.Height>0&&r.Width<100000&&r.Height<100000)
                        hit.Run=Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),
                            (int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
                }
                try{
                    var ranges=Selection(node);
                    if(ranges.Length!=0){
                        var mark=VisibleSelection(node,ranges,window);
                        if(!mark.Bounds.IsEmpty)return mark;
                        if(mark.CaretOnly)hit.CaretOnly=true;
                    }
                }catch(InvalidOperationException){
                    // A text leaf may expose no range while its document does.
                }
                if(role==ControlType.Document)break;
                node=textParents.GetParent(node);
            }
            return hit;
        }
        static Editor Query(IntPtr foreground,IntPtr hwnd,out AutomationElement text,out TextPatternRange[] ranges){
            text=null;ranges=null;
            if(hwnd==IntPtr.Zero||foreground==IntPtr.Zero||!IsWindowEnabled(hwnd)||!Native.IsWindowVisible(hwnd))return null;
            Rectangle bounds=Rectangle.Empty;
            if(StandardEdit(hwnd)){
                if((Native.GetWindowLong(hwnd,-16)&0x0800)!=0)return null; // ES_READONLY
                Edges rect;
                if(GetWindowRect(hwnd,out rect))bounds=Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B);
            }else{
                // Browsers can transfer focus without changing their HWND.
                var element=AutomationElement.FocusedElement;
                if(!Writable(element,out text,out ranges))return null;
                var rect=element.Current.BoundingRectangle;
                if(!rect.IsEmpty&&rect.Width>0&&rect.Height>0&&rect.Width<100000&&rect.Height<100000)
                    bounds=Rectangle.FromLTRB((int)rect.Left,(int)rect.Top,(int)rect.Right,(int)rect.Bottom);
            }
            return new Editor(foreground,hwnd,bounds);
        }
        static bool WeChatWindow(IntPtr window){
            uint id;
            if(GetWindowThreadProcessId(window,out id)==0)return false;
            try{
                using(var process=Process.GetProcessById((int)id)){
                    string name=process.ProcessName;
                    return string.Equals(name,"Weixin",StringComparison.OrdinalIgnoreCase)||
                           string.Equals(name,"WeChat",StringComparison.OrdinalIgnoreCase);
                }
            }catch(Exception){return false;}
        }
        static bool CaretAt(PressSample click,IntPtr focus){
            var gui=new CaretInfo{Size=Marshal.SizeOf(typeof(CaretInfo))};
            if(!GetGUIThreadInfo(0,ref gui)||gui.Active!=click.Window||gui.Focus!=focus||
               gui.Caret==IntPtr.Zero||GetAncestor(gui.Caret,2)!=click.Window||gui.MenuOwner!=IntPtr.Zero)return false;
            int height=gui.Rect.B-gui.Rect.T;
            if(height<2||height>96*click.Dpi)return false;
            var pt=new Point(gui.Rect.L,gui.Rect.T);
            if(!ClientToScreen(gui.Caret,ref pt))return false;
            return Math.Abs(pt.X-click.Point.X)<=520*click.Dpi&&
                pt.Y<=click.Point.Y+24*click.Dpi&&pt.Y+height>=click.Point.Y-24*click.Dpi;
        }
        // An empty custom edit may not provide a ValuePattern or a text
        // range yet. An explicit read-only flag must always win.
        static bool? ReadOnly(AutomationElement node){
            object flag=node.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true);
            if(flag is bool)return (bool)flag;
            var ranges=Selection(node);
            if(ranges.Length!=1)return null;
            var status=ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            return status is bool ? (bool?)status : null;
        }
        static Rectangle HitBounds(AutomationElement node,Point point){
            var r=node.Current.BoundingRectangle;
            if(r.IsEmpty||!(r.Width>0&&r.Height>0&&r.Width<100000&&r.Height<100000))return Rectangle.Empty;
            var rect=Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),
                (int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
            return rect.Contains(point)?rect:Rectangle.Empty;
        }
        static Editor ClickedEditor(PressSample click,IntPtr focus,bool chat){
            var point=click.Point;
            if(!click.Released||focus==IntPtr.Zero||!IsWindowEnabled(focus)||!Native.IsWindowVisible(focus)||
               StandardEdit(focus)||GetAncestor(focus,2)!=click.Window||
               GetAncestor(Native.WindowFromPoint(point),2)!=click.Window)return null;
            bool caret=chat&&CaretAt(click,focus);
            bool leaf=false;
            // A focused host can have a separate UIA element for the editor.
            // Look only along the clicked element's ancestry, never at text.
            try{
                var node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
                for(int level=0;node!=null&&level<5;level++){
                    var info=node.Current;
                    var role=info.ControlType;
                    if(info.IsOffscreen||!info.IsEnabled||info.IsPassword||
                       role==ControlType.Button||role==ControlType.Hyperlink)return null;
                    if(role==ControlType.Window)break;
                    if(role==ControlType.Text)leaf=true;
                    else if(role==ControlType.Edit||role==ControlType.Document||role==ControlType.Group||
                            role==ControlType.Pane||role==ControlType.Custom){
                        var rect=HitBounds(node,point);
                        bool edit=role==ControlType.Edit;
                        if(chat&&!edit){
                            string name=info.ClassName??"";
                            edit=name.EndsWith("ChatInputField",StringComparison.OrdinalIgnoreCase)||
                                 name.EndsWith("TextEdit",StringComparison.OrdinalIgnoreCase);
                        }
                        if(edit||role==ControlType.Document){
                            bool? readOnly=ReadOnly(node);
                            if(readOnly==true)return null;
                            if(!rect.IsEmpty&&(info.HasKeyboardFocus&&(edit||readOnly==false)||
                               chat&&edit&&(caret||click.Beam)))
                                return new Editor(click,focus,rect);
                            return null;
                        }
                        if(chat&&object.Equals(node.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true),true))
                            return null;
                    }else return null;
                    node=TreeWalker.RawViewWalker.GetParent(node);
                }
            }catch(Exception){
                // Lost UIA providers alone are not evidence of edit focus.
                if(!caret)return null;
            }
            if(!chat||(!caret&&(leaf||!click.Beam)))return null;
            // Some Weixin builds expose only a focused native host. Confine
            // the fallback to the clicked line, not the whole chat window.
            int x=(int)Math.Ceiling(42*click.Dpi),y=(int)Math.Ceiling(20*click.Dpi);
            return new Editor(click,focus,new Rectangle(point.X-x,point.Y-y,2*x+1,2*y+1));
        }
        void Poll(){
            // Only this background MTA calls other programs' accessibility
            // providers. Never wait on a slow provider in the render loop.
            int probe=0;
            PressSample checkedPress=null;
            bool chat=false;
            while(!stopped){
                if(Paused){latest=highlight=null;sample=null;press=null;Thread.Sleep(120);continue;}
                IntPtr window=Native.GetForegroundWindow(),focus=Native.FocusedWindow();
                AutomationElement text;
                TextPatternRange[] ranges;
                long started=Stopwatch.GetTimestamp();
                var drag=sample;
                var click=press;
                bool recent=click!=null&&started-click.Stamp<Stopwatch.Frequency*3/5;
                bool inspecting=drag!=null&&window==drag.Window&&started-drag.Stamp<Stopwatch.Frequency*9/10;
                Editor next;
                try{
                    next=Query(window,focus,out text,out ranges);
                }catch(Exception){
                    // The focused widget can be destroyed mid-query.
                    next=null;text=null;ranges=null;
                }
                var previous=latest;
                bool retained=click!=null&&previous!=null&&previous.Press==click&&previous.Focus==focus;
                if(next==null&&click!=null&&click.Released&&(recent||retained)&&
                   window==click.Window&&click==press&&!Paused&&!stopped){
                    try{
                        if(checkedPress!=click){chat=WeChatWindow(window);checkedPress=click;}
                        next=ClickedEditor(click,focus,chat);
                    }catch(Exception){/* the hit window was destroyed */}
                }
                latest=Valid(next,Stopwatch.Frequency);
                // Publish edit focus first. A selection provider can fail
                // independently; no UIA object ever leaves this worker.
                var mark=new TextHighlight();
                try{
                    if(!Paused&&!stopped)mark=VisibleSelection(text,ranges,window);
                }catch(Exception){/* A detached editor can still have a live document. */}
                if(inspecting&&!Paused&&!stopped){
                    // Check one location per poll to bound work on large pages.
                    int part=probe++%3;
                    Point point=part==0?drag.Start:part==1?drag.End:
                        new Point((drag.Start.X+drag.End.X)/2,(drag.Start.Y+drag.End.Y)/2);
                    var rect=mark.Bounds;
                    if(rect.IsEmpty||(!rect.Contains(drag.Start)&&!rect.Contains(drag.End))){
                        try{
                            var hit=SelectionAt(point,window);
                            if(!hit.Bounds.IsEmpty||rect.IsEmpty)mark=hit;
                        }catch(Exception){/* provider unavailable */}
                    }
                }
                highlight=(mark.Bounds.IsEmpty&&mark.Run.IsEmpty&&!mark.CaretOnly)||Stopwatch.GetTimestamp()-started>Stopwatch.Frequency/2?
                    null:Valid(new Editor(window,focus,mark,drag),Stopwatch.Frequency/2);
                // Keep rapid checks short. A long drag uses its own polling
                // cadence, and steady focus returns to the normal interval.
                int wait=inspecting?45:120;
                if(recent&&click.Released&&next==null)
                    wait=started-click.Stamp<Stopwatch.Frequency/6?35:85;
                lock(wake)if(!stopped&&click==press)Monitor.Wait(wake,wait);
            }
        }
        public void Dispose(){stopped=true;latest=highlight=null;sample=null;press=null;lock(wake)Monitor.Pulse(wake);}
    }
}
