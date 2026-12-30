using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Lihua {
    // The scene belongs to the menu, not to the desktop cursor. A command
    // can be replayed while the desktop actor is hidden or following text.
    internal sealed partial class DialView {
        DialEntry performing;
        Func<string,double,float,Bitmap> drawAct;
        double performanceAt,performanceLength;
        internal bool ShowingAct {get{return performing!=null;}}
        internal bool AnimatingAct {get;private set;}

        internal void PlayAct(DialEntry item,double now,double duration,Func<string,double,float,Bitmap> paint){
            performing=item;performanceAt=now;performanceLength=duration;
            drawAct=paint;AnimatingAct=dirty=true;
        }
        void StopAct(){
            performing=null;drawAct=null;AnimatingAct=false;
        }
        void DrawAct(Graphics g,double now,float scale){
            double elapsed=Math.Max(0,Math.Min(performanceLength,now-performanceAt));
            AnimatingAct=elapsed<performanceLength;
            var picture=drawAct(performing.Performance,elapsed,scale);
            float width=picture.Width/scale,height=picture.Height/scale;
            var saved=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.DrawImage(picture,new RectangleF(-width*.5f,-height*.5f-12,width,height),
                        new RectangleF(0,0,picture.Width,picture.Height),GraphicsUnit.Pixel);
            g.Restore(saved);
            Type(g,performing.Label,label,ink,0,53,99);
            if(AnimatingAct&&elapsed>0){
                using(var pen=new Pen(Color.FromArgb(148,21,21,23),2.15f)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawArc(pen,-82,-82,164,164,-90,(float)(360*elapsed/performanceLength));
                }
            }
        }
    }

    sealed partial class Cat {
        TrayDial PrepareDial(){
            if(dial==null){
                dial=new TrayDial(delegate{clock.Rate=FrameClock.DisplayRate;},AfterDial,SwitchSound);
                dial.StartAct=StartPerformance;
                dial.Perform=RenderPerformance;
                dial.ReleaseAct=ReleasePerformance;
                dial.ShopCommand=storeItem;
            }
            return dial;
        }
        Naiwa stageNaiwa;
        double stageDelay;
        string pendingAct;
        double StartNaiwa(string key){
            if(stageNaiwa==null){
                stageNaiwa=new Naiwa();
                stageNaiwa.Reset(-.55);
            }
            stageDelay=stageNaiwa.PrepareStage()*1000;
            pendingAct=key;
            switch(key){
                case "laugh":return stageDelay+17350+Naiwa.LaughLead*1000;
                case "sad":return stageDelay+6710;
                case "roll":return stageDelay+1290;
                default:return stageDelay+Naiwa.Duration(key)*1000+220;
            }
        }
        Bitmap RenderNaiwa(string key,double elapsed,float scale){
            // Advance the actual 3D rig. Keep automatic idle off after
            // short gestures and let the two long performances finish.
            int h=(int)Math.Round(119*scale);
            bool gesture=key!="laugh"&&key!="sad";
            Tile frame=null;
            do{
                if(pendingAct!=null&&stageTime+.001>=stageDelay){
                    stageNaiwa.Trigger(pendingAct);
                    pendingAct=null;
                }
                double end=pendingAct!=null?Math.Min(elapsed,stageDelay):elapsed;
                double d=Math.Min(.04,Math.Max(0,end-stageTime)*.001);
                frame=stageNaiwa.Draw(h,0,0,d,-.55,0,0,gesture||pendingAct!=null,false,"");
                stageTime+=d*1000;
            }while(elapsed-stageTime>.001);
            return frame.View;
        }
        double stageTime;
        double StartPerformance(string key){
            stageTime=0;
            return StartNaiwa(key);
        }
        Bitmap RenderPerformance(string key,double elapsed,float scale){
            return RenderNaiwa(key,elapsed,scale);
        }
        void ReleasePerformance(){
            if(stageNaiwa!=null){stageNaiwa.Dispose();stageNaiwa=null;}
        }
    }
}
