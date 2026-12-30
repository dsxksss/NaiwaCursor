using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Lihua {
    sealed partial class Cat {
        static readonly string InstalledVersion=typeof(Cat).Assembly.GetName().Version.ToString(3);
        ToolStripMenuItem updateItem,autoUpdateItem;
        UpdateFeed availableUpdate;
        bool checking,interactive,downloading,prompting;
        string notifiedVersion="";
        System.Windows.Forms.Timer updateTimer;
        Control updateDispatch;
        Form updateProgress;
        string NoChecks { get{return Path.Combine(Path.GetDirectoryName(settings),"manual-updates");} }
        void AddUpdateItems(ToolStripItemCollection items){
            updateItem=Item(items,"检查更新",ManualUpdate);
            autoUpdateItem=Item(items,"自动检查更新",ToggleUpdateChecks);
            autoUpdateItem.Checked=probe||!File.Exists(NoChecks);
        }
        void VisitStore(){
            if(probe)return;
            try{Process.Start(new ProcessStartInfo(UpdateTrust.Website+"#store"){UseShellExecute=true});}
            catch{MessageBox.Show("请在浏览器打开 "+UpdateTrust.Website,"奶蛙指针 · 角色下载");}
        }
        void StartUpdates(){
            updateDispatch=new Control();
            updateDispatch.CreateControl();
            updateTimer=new System.Windows.Forms.Timer();
            updateTimer.Interval=12000;
            updateTimer.Tick+=delegate{
                updateTimer.Interval=6*60*60*1000;
                if(autoUpdateItem.Checked&&!checking&&!downloading&&!prompting)CheckUpdate(false);
            };
            updateTimer.Start();
            tray.BalloonTipClicked+=delegate{
                if(!closing&&!downloading&&!prompting&&availableUpdate!=null)ManualUpdate();
            };
        }
        void StopUpdates(){
            if(updateTimer!=null)updateTimer.Dispose();
            if(updateDispatch!=null)updateDispatch.Dispose();
            if(updateProgress!=null)updateProgress.Dispose();
        }
        void ToggleUpdateChecks(){
            bool enable=!autoUpdateItem.Checked;
            if(!probe){
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(settings));
                    if(enable)File.Delete(NoChecks);else File.WriteAllText(NoChecks,"manual");
                }catch{MessageBox.Show("无法保存设置，请确认当前用户可以写入设置目录。","奶蛙指针");return;}
            }
            autoUpdateItem.Checked=enable;
            if(enable&&!probe&&!checking&&!downloading&&!prompting)CheckUpdate(false);
        }
        string UpdateDetail(){
            if(downloading)return "正在下载并校验";
            if(checking)return "正在检查…";
            return availableUpdate==null?"当前 v"+InstalledVersion:"可更新到 v"+availableUpdate.VersionText;
        }
        void RefreshUpdateStatus(){
            bool has=availableUpdate!=null;
            updateItem.Text=downloading?"正在更新":checking?"检查中…":has?"立即更新":"检查更新";
            updateItem.Enabled=!downloading&&!prompting;
            tray.Text="奶蛙指针"+(paused?"（已隐藏）":"")+"\n"+(has?"有新版 v"+availableUpdate.VersionText+" · 右键管理":"左键显示或隐藏，右键设置");
        }
        void PostUpdate(Action action){
            try{updateDispatch.BeginInvoke((MethodInvoker)delegate{if(!closing)action();});}
            catch(InvalidOperationException){} // Queued callback after shutdown.
        }
        void ManualUpdate(){
            if(probe||closing||downloading||prompting)return;
            if(checking){interactive=true;return;}
            if(availableUpdate!=null){OfferUpdate();return;}
            CheckUpdate(true);
        }
        void CheckUpdate(bool requested){
            checking=true;interactive=requested;RefreshUpdateStatus();
            if(requested)tray.ShowBalloonTip(2000,"奶蛙指针","正在检查更新…",ToolTipIcon.Info);
            ThreadPool.QueueUserWorkItem(delegate{
                UpdateFeed found=null; string error=null;
                try{found=UpdateFeed.Check();}
                catch(Exception e){error=e.Message;}
                PostUpdate(delegate{
                    bool show=interactive;
                    checking=interactive=false;
                    if(!show&&!autoUpdateItem.Checked){RefreshUpdateStatus();return;}
                    if(found!=null)availableUpdate=found.IsNewer?found:null;
                    RefreshUpdateStatus();
                    if(show){
                        if(error!=null)MessageBox.Show(error+"\n当前版本可以继续使用。","奶蛙指针 · 检查更新");
                        else if(availableUpdate==null)MessageBox.Show("目前已是最新版本 v"+InstalledVersion+"。","奶蛙指针");
                        else OfferUpdate();
                    }else if(found!=null&&found.IsNewer&&notifiedVersion!=found.VersionText){
                        notifiedVersion=found.VersionText;
                        tray.ShowBalloonTip(10000,"奶蛙指针有新版 v"+found.VersionText,
                            "点击查看改动并更新，也可以稍后在「管理」里更新。",ToolTipIcon.Info);
                    }
                });
            });
        }
        void OfferUpdate(){
            var item=availableUpdate;
            if(item==null||!item.IsNewer||closing||downloading||prompting)return;
            prompting=true;RefreshUpdateStatus();
            try{
                string notes=item.Notes;
                if(notes.Length>520)notes=notes.Substring(0,520)+"…";
                if(MessageBox.Show("v"+InstalledVersion+"  →  v"+item.VersionText+"    ·    "+((item.Size+1023)/1024)+" KB\n\n"+
                    notes+"\n\n现在下载并重启奶蛙指针吗？会保留原来的设置。","奶蛙指针 · 发现新版本",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            }finally{prompting=false;RefreshUpdateStatus();}
            if(closing)return;
            downloading=true;RefreshUpdateStatus();
            var window=new Form{Text="奶蛙指针 · 正在更新",StartPosition=FormStartPosition.CenterScreen,
                AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(364,104),BackColor=Color.White,
                FormBorderStyle=FormBorderStyle.FixedDialog,ControlBox=false,ShowInTaskbar=true};
            var status=new Label{Text="正在下载 v"+item.VersionText,AutoSize=true,Left=22,Top=21};
            var bar=new ProgressBar{Left=22,Top=53,Width=320,Height=19};
            window.Controls.Add(status);window.Controls.Add(bar);
            updateProgress=window;window.Show();
            ThreadPool.QueueUserWorkItem(delegate{
                string path=null;string failure=null;
                try{
                    path=Path.Combine(Path.GetTempPath(),"Naiwa-"+Guid.NewGuid().ToString("N")+".exe");
                    int shown=-1;
                    item.Download(path,delegate(long value,long total){
                        int percent=(int)Math.Max(0,Math.Min(100,value*100/Math.Max(1,total)));
                        if(percent==shown)return;
                        shown=percent;
                        PostUpdate(delegate{
                            if(window.IsDisposed)return;
                            bar.Value=percent;
                            status.Text=percent==100?"正在校验并准备重启…":"正在下载 v"+item.VersionText+"    "+percent+"%";
                        });
                    });
                }catch(Exception e){failure=e.Message;}
                PostUpdate(delegate{
                    try{
                        if(failure!=null)throw new IOException(failure);
                        PortableUpdate.Begin(path,item.Sha256);
                        Quit();
                    }catch(Exception e){
                        availableUpdate=null;
                        window.Dispose();
                        MessageBox.Show("更新未完成，原版本仍可使用。\n"+e.Message+
                            "\n请确认程序在可写目录中，或从下载站手动更新。\n"+UpdateTrust.Website,"奶蛙指针 · 更新失败");
                    }finally{
                        if(failure==null&&path!=null)try{File.Delete(path);}catch{}
                        if(!window.IsDisposed)window.Dispose();
                        updateProgress=null;downloading=false;
                        if(!closing)RefreshUpdateStatus();
                    }
                });
            });
        }
    }
}
