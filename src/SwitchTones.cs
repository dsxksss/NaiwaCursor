using System;
using System.IO;
using System.Media;

namespace Lihua {
    sealed partial class Cat {
        SwitchTones switchTones;
        void SwitchSound(DialEntry item){
            // Turning sound off gets one last acknowledgement. Other
            // switches stay silent until sound is explicitly turned on.
            if(probe||(!sound&&item.Command!=soundItem))return;
            try{
                if(switchTones==null)switchTones=new SwitchTones();
                switchTones.Play(item.Checked);
            }catch(InvalidOperationException){}catch(IOException){}catch(TimeoutException){}
        }
    }

    // Two very short, rounded notes with a soft attack and a dry contact
    // transient. Produce PCM once, so the tray never launches a player
    // or reads a file when switching settings.
    internal sealed class SwitchTones : IDisposable {
        const int Rate=44100;
        const double Tau=2*Math.PI;
        readonly SoundPlayer up,down;
        internal SwitchTones(){
            up=new SoundPlayer(new MemoryStream(Wave(true),false));
            down=new SoundPlayer(new MemoryStream(Wave(false),false));
            up.Load();down.Load();
        }
        internal void Play(bool enabled){(enabled?up:down).Play();}
        public void Dispose(){
            up.Stream.Dispose();down.Stream.Dispose();
            up.Dispose();down.Dispose();
        }
        static double Note(double t,double hz,double decay){
            if(t<=0)return 0;
            double phase=Tau*hz*(t+.0014*(1-Math.Exp(-t/.009)));
            double tone=Math.Sin(phase)+.20*Math.Sin(2.01*phase)*Math.Exp(-t/.022);
            return (1-Math.Exp(-t/.0016))*Math.Exp(-t/decay)*tone;
        }
        internal static byte[] Wave(bool on){
            const int n=Rate*17/100;
            using(var stream=new MemoryStream(44+2*n))
            using(var writer=new BinaryWriter(stream)){
                writer.Write(0x46464952);writer.Write(36+n*2);writer.Write(0x45564157);
                writer.Write(0x20746d66);writer.Write(16);writer.Write((short)1);writer.Write((short)1);
                writer.Write(Rate);writer.Write(Rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(0x61746164);writer.Write(n*2);
                for(int i=0;i<n;i++){
                    double t=(double)i/Rate;
                    double sample=.17*Note(t,on?587.33:783.99,.017)
                        +.21*Note(t-.041,on?880:493.88,on?.031:.026)
                        +.055*Note(t,1680,.004);
                    writer.Write((short)(32767*sample*Math.Min(1,(n-i)/640.0)));
                }
                return stream.ToArray();
            }
        }
    }
}
