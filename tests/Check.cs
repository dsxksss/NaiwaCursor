using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
class Check {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static object Get(object x,string k) {
        var f=x.GetType().GetField(k,F);if(f!=null)return f.GetValue(x);
        return x.GetType().GetProperty(k,F).GetValue(x,null);
    }
    static void Set(object x,string k,object v){x.GetType().GetField(k,F).SetValue(x,v);}
    static object Call(object x,string method,params object[] args){return x.GetType().GetMethod(method,F).Invoke(x,args);}
    static void Assert(bool pass,string cause){if(!pass)throw new InvalidOperationException(cause);}
    static void CollectStandard(ToolStripItemCollection children,HashSet<object> leaves){
        foreach(ToolStripItem item in children){
            var entry=item as ToolStripMenuItem;
            if(entry==null)continue;
            if(entry.HasDropDownItems&&!(entry.DropDownItems[0] is ToolStripControlHost))
                CollectStandard(entry.DropDownItems,leaves);
            else leaves.Add(entry);
        }
    }
    static void CollectDial(Array groups,HashSet<object> leaves){
        foreach(object entry in groups){
            string title=(string)Get(entry,"Title");
            Assert(!String.IsNullOrEmpty(title),"blank caption");
            var children=(Array)Get(entry,"Children");
            if(children.Length>0)CollectDial(children,leaves);
            else {
                var command=Get(entry,"Command");
                Assert(command!=null,"unbound action: "+title);
                leaves.Add(command);
            }
        }
    }
    static void CheckMenu(object app,Assembly lib,Array groups){
        var standard=new HashSet<object>();var radial=new HashSet<object>();
        CollectStandard(((ContextMenuStrip)Get(app,"menu")).Items,standard);
        CollectDial(groups,radial);
        // The store is the dedicated hub button, outside the 8 sectors.
        var store=(ToolStripMenuItem)Get(app,"storeItem");
        Assert(store.Enabled&&store.Text=="角色商店","standard store command");
        radial.Add(store);
        Assert(groups.Length==8&&standard.SetEquals(radial),"menu parity");
        Console.WriteLine("Menu actions "+standard.Count);
        using(var sheet=new Bitmap(1500,1000))
        using(var canvas=Graphics.FromImage(sheet)){
            canvas.Clear(Color.FromArgb(228,238,241));
            int[] viewIds={-1,0,3,4,5,7};
            for(int i=0;i<viewIds.Length;i++){
                int id=viewIds[i];
                var type=lib.GetType("Lihua.DialView",true);
                using(var dial=(IDisposable)Activator.CreateInstance(type,F,null,new object[]{groups,"72 px   ·   1×"},null))
                using(var image=new Bitmap(500,500))
                using(var g=Graphics.FromImage(image)){
                    Assert((string)Get(Get(dial,"home"),"Title")=="奶蛙","dial name");
                    for(int t=0;t<=1550;t+=25){
                        if(id>=0&&t==350){
                            Call(dial,"Select",id,-1,(double)t);Call(dial,"Reveal",(double)t);
                        }
                        if(id>=0&&t==750)Call(dial,"Select",id,id==3?4:0,(double)t);
                        g.Clear(Color.Transparent);
                        Call(dial,"Paint",g,1f,new PointF(250,250),(double)t);
                    }
                    canvas.DrawImageUnscaled(image,500*(i%3),500*(i/3));
                }
            }
            sheet.Save("menus.png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void CheckStore(object app,Assembly lib,Array groups){
        string before=(string)Call(app,"SettingsLine");
        var dial=Call(app,"PrepareDial");
        var view=Activator.CreateInstance(lib.GetType("Lihua.DialView",true),F,null,new object[]{groups,"72 px   ·   1×"},null);
        Set(dial,"View",view);
        var surface=lib.GetType("Lihua.Tile",true).GetMethod("Surface").Invoke(null,new object[]{500});
        Set(dial,"surface",surface);
        Set(dial,"scale",2f);
        Call(dial,"Hover",new Point(500,500));
        Assert(!(bool)Get(view,"OverStore"),"blank hub is not a button");
        Call(dial,"Hover",new Point(500,588));
        Assert((bool)Get(view,"OverStore"),"store entry hit at 200%");
        Call(dial,"OpenStore",450d);
        Assert((double)Get(dial,"storeAt")==450d,"store opened in dial");
        using(var picture=new Bitmap(1000,1000))
        using(var g=Graphics.FromImage(picture)){
            Action<double> paint=delegate(double t){
                g.Clear(Color.FromArgb(228,238,241));
                Call(dial,"PaintMenu",g,2f,new PointF(500,500),t);
            };
            for(int t=450;t<1000;t+=25)paint(t);
            Assert((float)Get(view,"ColorCover")==1f,"store reveal incomplete");
            Assert(Get(app,"stageNaiwa")!=null,"character preview missing");
            picture.Save("store.png",System.Drawing.Imaging.ImageFormat.Png);
            Call(dial,"Hover",new Point(500,588));
            Assert(!(bool)Get(view,"OverStore"),"entry still active while shopping");
            Call(dial,"Hover",new Point(500,740));
            Assert((bool)Get(view,"OverStore"),"back button hit at 200%");
            Call(dial,"BackStore",1000d);
            paint(1100);paint(1200);
            Assert((double)Get(dial,"storeAt")<0&&!(bool)Get(view,"Closing"),"return to dial");
            Assert(Get(app,"stageNaiwa")==null,"store preview retained");
            Call(dial,"ProcessCmdKey",new Message(),Keys.S);
            Assert((double)Get(dial,"storeAt")>=0,"store shortcut");
            Call(dial,"ProcessCmdKey",new Message(),Keys.Escape);
            paint(1500);
            Assert((double)Get(dial,"storeAt")<0&&!(bool)Get(view,"Closing"),"escape to dial");
            // Exercise the real release handlers without taking mouse capture
            // or sending any events to the user's desktop.
            Action<int> click=delegate(int y){
                Call(dial,"Hover",new Point(500,y));
                Set(dial,"storePress",Get(view,"OverStore"));
                Set(dial,"pressed",true);
                Call(dial,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,500,y,0));
            };
            click(588);
            Assert((double)Get(dial,"storeAt")>=0,"store click");
            paint(1600);click(740);paint(1900);
            Assert((double)Get(dial,"storeAt")<0&&!(bool)Get(view,"Closing"),"return click");
        }
        Assert((string)Call(app,"SettingsLine")==before,"store changed preferences");
        Console.WriteLine("Store: entry, portrait, return, S and Esc OK");
    }
    static void CheckPreferences(object app){
        string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile-"+Guid.NewGuid().ToString("N"));
        string previous=Path.Combine(root,"奶娃指针","settings.ini");
        string current=Path.Combine(root,"奶蛙指针","settings.ini");
        string previousLine="v1,2,4,1,1,1,1,1,0,1,0,AFBB00";
        string currentLine="v1,1,3,1,0,1,1,1,0,1,1,123456";
        Set(app,"settings",current);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(previous));
            File.WriteAllText(previous,previousLine);
            Call(app,"ReadSettings");
            Assert((string)Call(app,"SettingsLine")==previousLine,"legacy preferences");
            Assert(!File.Exists(current),"unexpected settings write on read");
            Directory.CreateDirectory(Path.GetDirectoryName(current));
            File.WriteAllText(current,currentLine);
            Call(app,"ReadSettings");
            Assert((string)Call(app,"SettingsLine")==currentLine,"current preferences take precedence");
            Assert(File.ReadAllText(previous)==previousLine,"legacy preferences changed");
            Console.WriteLine("Preferences: legacy fallback and current priority OK");
        }finally{
            foreach(string file in new[]{previous,current}){
                File.Delete(file);
                string directory=Path.GetDirectoryName(file);
                if(Directory.Exists(directory))Directory.Delete(directory);
            }
            if(Directory.Exists(root))Directory.Delete(root);
        }
    }
    static int tests;
    static string[] acts={"left","right","both","roll","purr","spin","stretch","sleep","wake","load","type","link","resize","blocked"};
    [STAThread] static int Main(string[] args) {
        try{
            string path=Path.GetFullPath(args[0]);
            var lib=Assembly.LoadFrom(path);
            var stamp=FileVersionInfo.GetVersionInfo(path);
            Assert(stamp.ProductName=="奶蛙指针"&&stamp.FileVersion=="1.0.8.0","file metadata");
            var type=lib.GetType("Lihua.Cat",true);

            using(var app=(IDisposable)Activator.CreateInstance(type,F,null,new object[]{true},null)) {
                Assert((bool)Get(app,"probe"),"test mode");
                Assert(!(bool)Get(Get(app,"layer"),"InputReady"),"raw listener");
                Assert(!((NotifyIcon)Get(app,"tray")).Visible,"tray icon visible");
                Assert(((NotifyIcon)Get(app,"tray")).Text.StartsWith("奶蛙指针"),"tray name");
                Assert(((ToolStripMenuItem)Get(app,"exitItem")).Text=="退出奶蛙指针","exit item");
                string settings=(string)Get(app,"settings");
                Assert(settings.EndsWith(@"奶蛙指针\settings.ini"),"settings path");
                Assert(Path.GetFileName((string)Get(Get(app,"startup"),"PathName"))=="奶蛙指针.lnk","shortcut");
                CheckPreferences(app);
                Set(app,"settings",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test.ini"));
                for(int k=0;k<20;k++){
                    string preset="v1,"+(k/5)+","+(k%5)+",1,0,1,1,1,0,1,"+(k%2);
                    Call(app,"ApplySettings",preset);
                    Assert((string)Call(app,"SettingsLine")==preset,"size/speed/click feedback settings");
                }
                string row="v1,1,1,1,0,1,1,1,0,1,1,AFBB00";
                Call(app,"ApplySettings",row);
                Assert((string)Call(app,"SettingsLine")==row,"settings round trip");
                Call(app,"RefreshMenu");
                var groups=(Array)Call(app,"Commands");
                CheckMenu(app,lib,groups);
                CheckStore(app,lib,groups);
                var greeting=groups.GetValue(0);
                var laugh=((Array)Get(greeting,"Children")).GetValue(0);
                Assert((string)Get(laugh,"Title")=="捧腹大笑"&&Get(laugh,"Command")==Get(app,"laughItem"),"menu command");
                var renderer=Get(app,"naiwa");
                var area=Screen.PrimaryScreen.Bounds;
                Point center=new Point(area.X+area.Width/2,area.Y+area.Height/2);
                double now=1000;
                Action<Point,string,bool,bool> frame=delegate(Point pos,string kind,bool held,bool focused){
                    Call(app,"ProcessPointer",pos,now+=1000d/60,true,kind,held,focused);
                    Assert(Get(app,"naiwaTile")!=null,"empty tile");
                    Assert(!double.IsNaN((double)Get(app,"previousX")),"NaN position");
                    tests++;
                };
                frame(center,"",false,false);

                var actions=((ToolStripMenuItem)Get(app,"tricks")).DropDownItems;
                Assert(actions.Count==acts.Length,"action count");
                for(int i=0;i<acts.Length;i++){
                    Call(app,"BeforeMenu");Call(app,"AfterDial",actions[i]);
                    Assert((string)Get(app,"action")==acts[i],"menu key "+acts[i]);
                    frame(center,"",false,false);
                    Assert((string)Get(app,"lastClip")==acts[i],"gesture missing "+acts[i]);
                }
                Call(app,"BeforeMenu");Call(app,"AfterDial",Get(app,"sadItem"));
                Assert((string)Get(app,"action")=="sad","sad did not queue");
                frame(center,"",false,false);
                Assert((string)Get(app,"lastClip")=="sad","manual sad");
                Call(app,"BeforeMenu");Call(app,"AfterDial",Get(laugh,"Command"));
                Assert((string)Get(app,"action")=="laugh","laugh did not queue");
                frame(center,"",false,false);
                Assert((string)Get(app,"lastClip")=="laugh","manual laugh");
                for(int k=0;k<180;k++)frame(new Point(center.X+k%2,center.Y),"link",false,false);
                Assert((string)Get(app,"lastClip")=="laugh","stationary link or jitter interrupted idle");

                var moved=new Point(center.X+40,center.Y+22);
                frame(moved,"",true,false);
                Assert((string)Get(app,"lastClip")!="laugh","new action did not stop the laugh");
                for(int k=1;k<=25;k++)frame(new Point(moved.X+k*2,moved.Y),"",true,false);
                Assert((bool)Get(app,"drag")&&(string)Get(app,"lastClip")=="drag","no drag");
                frame(moved,"",false,false);
                Assert(!(bool)Get(app,"drag"),"drag stuck");
                Set(app,"wheelAccum",120d);frame(moved,"",false,false);
                Assert((string)Get(app,"lastClip")=="roll","wheel roll");
                frame(moved,"load",false,false);
                Assert((string)Get(app,"lastClip")=="load","busy indicator");
                var scene=(ToolStripMenuItem)Get(app,"sceneItem");
                scene.PerformClick();frame(moved,"load",false,false);
                Assert((string)Get(app,"lastClip")!="load","busy gesture after scene switch off");
                scene.PerformClick();
                frame(center,"text",false,false);
                Assert(!(bool)Get(Get(app,"reading"),"Active"),"text hover triggered avoidance");
                frame(center,"text",false,true);
                Assert((bool)Get(Get(app,"reading"),"Active"),"focused editor not avoided");

                Call(app,"ProcessPointer",Point.Empty,now+=1000d/60,false,"",false,true);
                Assert((bool)Get(app,"hiddenPointer")&&!(bool)Get(app,"initial"),"disappeared while typing");
                frame(center,"text",true,false);
                frame(moved,"text",true,false);
                Assert(!(bool)Get(app,"drag")&&(bool)Get(Get(app,"selection"),"Active"),"selection triggered dragging");
                frame(moved,"text",false,false);
                Assert((bool)Get(Get(app,"reading"),"Active"),"selection after release");
                Call(app,"BeforeMenu");Call(app,"AfterDial",Get(app,"bonesItem"));
                Assert((bool)Get(renderer,"Bones"),"skeleton toggle");
                frame(center,"",false,false);
                Call(app,"BeforeMenu");Call(app,"AfterDial",Get(app,"bonesItem"));
                Assert(!(bool)Get(renderer,"Bones"),"skeleton toggle off");
                string mood="";
                for(int k=0;k<420;k++){
                    frame(center,"",false,false);
                    string clip=(string)Get(app,"lastClip");
                    if(mood==""&&(clip=="laugh"||clip=="sad"))mood=clip;
                }
                Assert(mood!="","no idle mood");

                Console.WriteLine("OK frames="+tests+" actions="+(acts.Length+2)+" idle="+mood+" final="+Get(app,"lastClip"));
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.GetBaseException());return 1;}
    }
}
