using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Text;
using System.Threading;

namespace ApexTiming {
    public sealed class Car {
        public int Index, DriverId, TeamId, Number, Position, Lap, Pit, Stops, Sector, Invalid, Penalties, Warnings, Result, DriverStatus;
        public int Tyre = -1, TyreAge, Speed, Best, Last, FrontMs, LeaderMs, EstimatedFrontMs, EstimatedLeaderMs, PreviousPosition, Grid, Livery, ErsPct=-1, FiaFlag;
        public float Distance, TotalDistance, Wear = -1;
        public string Name = "", PacketName = "";
        public bool Player, MyTeam, HasParticipant, HasLap, HasStatus, HasTelemetry, HasDamage, Drs, Aero, Overtake, WrongWay, Regulations2026;
        public long HighlightUntil;
        public string Highlight = "";
        public int CurrentMs, PreviousBest, StagePlace, LiveDeltaMs=Int32.MinValue, ProjectedMs;
        public bool Eliminated, Flying;
        public int PitStopMs, LastPitCount, PenaltyType=-1, Infringement=-1;
        public long PitExitUntil, PitStopUntil, NoticeUntil;
        public string Notice="";
        public int[] CurrentSectors=new int[3], SectorBest=new int[3], BestLapSectors=new int[3], FinishedSectors=new int[3];
        public long FinishedUntil;
        public Car Copy() {
            Car copy=(Car)MemberwiseClone();
            copy.CurrentSectors=(int[])CurrentSectors.Clone(); copy.SectorBest=(int[])SectorBest.Clone();
            copy.BestLapSectors=(int[])BestLapSectors.Clone(); copy.FinishedSectors=(int[])FinishedSectors.Clone();
            return copy;
        }
    }
    public sealed class RaceEvent {
        public string Kind, Detail;
        public int CarIndex;
        public long Until;
        public RaceEvent Copy() { return (RaceEvent)MemberwiseClone(); }
    }
    public sealed class RaceView {
        public ulong SessionId;
        public int Format, SessionType, Track, TotalLaps, TrackLength, TimeLeft, Safety, Weather, AirTemp, TrackTemp, StartLights, Player = 255, RainChance=-1, ForecastMinute;
        public bool Red, Yellow, Ended, Preview, HasSession, HasLap;
        public int YellowSectors, FlagSafetyType;
        public string Flag="", FlagDetail="";
        public long FlagUntil;
        public long LastPacket;
        public Car[] Cars = new Car[0];
        public List<RaceEvent> Events = new List<RaceEvent>();
        public bool Race { get { return SessionType >= 15 && SessionType <= 17; } }
        public bool Qualifying { get { return SessionType >= 5 && SessionType <= 14; } }
    }
    // Samples are kept in distance order so a missing game delta can be estimated
    // from the time at which the reference car passed the same distance.
    sealed class DistanceTrail {
        const int Capacity=3000;
        readonly float[] distances=new float[Capacity], times=new float[Capacity];
        int start, count;
        public void Clear() { start=0; count=0; }
        int At(int i) { return (start+i)%Capacity; }
        public void Add(float time,float distance) {
            if(count>0) {
                int last=At(count-1);
                if(time<times[last]-.25f || distance<distances[last]-20) Clear();
                else if(time-times[last]<.09f || distance<=distances[last]) return;
            }
            int slot;
            if(count==Capacity) { slot=start; start=(start+1)%Capacity; }
            else { slot=At(count); count++; }
            times[slot]=time; distances[slot]=distance;
        }
        public bool TimeAt(float distance,out float time) {
            time=0; if(count<2 || distance<distances[At(0)] || distance>distances[At(count-1)]) return false;
            int lo=0, hi=count-1;
            while(hi-lo>1) { int mid=(lo+hi)/2; if(distances[At(mid)]<=distance) lo=mid; else hi=mid; }
            int a=At(lo), b=At(hi); float span=distances[b]-distances[a];
            if(span<=0) return false;
            time=times[a]+(times[b]-times[a])*(distance-distances[a])/span; return true;
        }
    }
    // A lap's elapsed time at each sampled distance, used for provisional comparisons.
    sealed class LapTrace {
        const int Capacity=1200;
        readonly float[] distance=new float[Capacity];
        readonly int[] ms=new int[Capacity];
        int count;
        public void Clear() { count=0; }
        public void Add(float d,int t) {
            if(d<0 || t<=0) return;
            if(count>0 && (d<distance[count-1]-30 || t<ms[count-1]-1000)) Clear();
            if(count>0 && d-distance[count-1]<8) return;
            if(count<Capacity) { distance[count]=d; ms[count]=t; count++; }
        }
        public void CopyFrom(LapTrace other) {
            count=other.count; Array.Copy(other.distance,distance,count); Array.Copy(other.ms,ms,count);
        }
        public bool Complete(int length) {
            return count>8 && length>0 && distance[0]<100 && distance[count-1]>length-120;
        }
        public bool TimeAt(float d,out int time) {
            time=0; if(count<2 || d<distance[0] || d>distance[count-1]) return false;
            int lo=0, hi=count-1;
            while(hi-lo>1) { int mid=(lo+hi)/2; if(distance[mid]<=d) lo=mid; else hi=mid; }
            float span=distance[hi]-distance[lo]; if(span<=0) return false;
            time=(int)Math.Round(ms[lo]+(ms[hi]-ms[lo])*(d-distance[lo])/span); return true;
        }
    }
    public static class Names {
        public static readonly Dictionary<int,string> Drivers = new Dictionary<int,string> {
            {0,"Carlos Sainz"},{2,"Daniel Ricciardo"},{3,"Fernando Alonso"},{4,"Felipe Massa"},
            {7,"Lewis Hamilton"},{9,"Max Verstappen"},{10,"Nico Hülkenberg"},{11,"Kevin Magnussen"},
            {14,"Sergio Pérez"},{15,"Valtteri Bottas"},{17,"Esteban Ocon"},{19,"Lance Stroll"},
            {50,"George Russell"},{54,"Lando Norris"},{58,"Charles Leclerc"},{59,"Pierre Gasly"},
            {62,"Alexander Albon"},{80,"Guanyu Zhou"},{94,"Yuki Tsunoda"},{112,"Oscar Piastri"},
            {113,"Liam Lawson"},{132,"Logan Sargeant"},{136,"Jack Doohan"},{147,"Oliver Bearman"},
            {149,"Isack Hadjar"},{161,"Gabriel Bortoleto"},{162,"Franco Colapinto"},
            {165,"Kimi Antonelli"},{170,"Sonny Hayes"},{188,"Arvid Lindblad"},{171,"Joshua Pearce"}
        };
        public static readonly string[] Tracks = {
            "Melbourne","","Shanghai","Sakhir","Barcelona","Monaco","Montréal","Silverstone","","Hungaroring",
            "Spa-Francorchamps","Monza","Singapore","Suzuka","Abu Dhabi","Austin","São Paulo","Spielberg","","Mexico City",
            "Baku","","","","","","Zandvoort","Imola","","Jeddah","Miami","Las Vegas","Lusail","","","","","","",
            "Silverstone Reverse","Spielberg Reverse","Zandvoort Reverse","Madrid"
        };
        public static string Track(int id) { return id >= 0 && id < Tracks.Length && Tracks[id] != "" ? Tracks[id] : "Circuit"; }
        public static int TeamBase(int id) {
            if (id >= 476 && id <= 486) return id - 476;
            if (id >= 185 && id <= 194) return id - 185;
            if (id >= 0 && id <= 9) return id;
            return -1;
        }
        public static string Team(int id) {
            string[] names = {"Mercedes","Ferrari","Red Bull Racing","Williams","Aston Martin","Alpine","Racing Bulls","Haas","McLaren","Audi","Cadillac"};
            int b = TeamBase(id);
            if (b == 9 && id < 476) return "Sauber";
            if (b >= 0) return names[b];
            if (id == 104) return "My Team";
            if (id == 129 || id == 155) return "Konnersport";
            if (id == 142 || id == 154) return "APXGP";
            if (id == 41) return "F1 Generic";
            return "Custom team";
        }
        public static string Short(string name) {
            if (String.IsNullOrWhiteSpace(name)) return "---";
            string[] parts = name.Trim().Split(new char[]{' '}, StringSplitOptions.RemoveEmptyEntries);
            string s = parts.Length == 0 ? name : parts[parts.Length-1];
            s = s.Normalize(NormalizationForm.FormD);
            StringBuilder b = new StringBuilder();
            foreach (char c in s) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && Char.IsLetterOrDigit(c)) b.Append(c);
            return (b.Length > 3 ? b.ToString(0,3) : b.ToString()).ToUpperInvariant();
        }
        public static string Surname(string name) {
            if(String.IsNullOrWhiteSpace(name)) return "---";
            string[] parts=name.Trim().Split(new char[]{' '},StringSplitOptions.RemoveEmptyEntries);
            return parts[parts.Length-1].ToUpperInvariant();
        }
    }

    public sealed class Telemetry {
        private readonly object gate = new object();
        private Car[] cars = MakeCars();
        private DistanceTrail[] trails=MakeTrails();
        private LapTrace[] lapTraces=MakeLapTraces(), bestTraces=MakeLapTraces();
        private int[] traceBestMs=new int[24], historyCount=new int[24], historyFloor=new int[24], historyFirst=new int[24];
        private float sector2Start, sector3Start;
        private int lapFieldOrder;
        private List<RaceEvent> events = new List<RaceEvent>();
        private ulong uid;
        private int format, sessionType, track = -1, totalLaps, trackLength, timeLeft, safety, weather, air, trackTemp, startLights, player = 255, rainChance=-1, forecastMinute;
        private bool red, yellow, ended, hasSession, hasLap;
        private int yellowSectors, flagSafetyType, lastRemaining=-1;
        private string flag="", flagDetail="";
        private long flagUntil;
        private long redSince;
        private long lastPacket;
        private UdpClient udp;
        private Thread thread;
        private volatile bool running;
        public string Error { get; private set; }
        public bool Listening { get { return running; } }
        public int LocalPort { get { return udp==null?0:((IPEndPoint)udp.Client.LocalEndPoint).Port; } }
        static Car[] MakeCars() { Car[] a = new Car[24]; for (int i=0;i<a.Length;i++) a[i]=new Car{Index=i}; return a; }
        static DistanceTrail[] MakeTrails() { DistanceTrail[] a=new DistanceTrail[24]; for(int i=0;i<a.Length;i++) a[i]=new DistanceTrail(); return a; }
        static LapTrace[] MakeLapTraces() { LapTrace[] a=new LapTrace[24]; for(int i=0;i<a.Length;i++) a[i]=new LapTrace(); return a; }
        static long Now { get { return DateTime.UtcNow.Ticks; } }
        public bool Start(int port) {
            Stop(); Error = "";
            try {
                udp = new UdpClient(new IPEndPoint(IPAddress.Any,port));
                udp.Client.ReceiveTimeout=1000;
                running=true;
                thread=new Thread(Receive); thread.IsBackground=true; thread.Name="F1 telemetry"; thread.Start(); return true;
            } catch (Exception ex) { Error=ex.Message; if (udp!=null) udp.Close(); udp=null; running=false; return false; }
        }
        public void Stop() {
            running=false;
            if (udp!=null) { udp.Close(); udp=null; }
            if (thread!=null) { thread.Join(1200); thread=null; }
        }
        void Receive() {
            UdpClient local=udp;
            while (running) {
                try { IPEndPoint ep=new IPEndPoint(IPAddress.Any,0); byte[] data=local.Receive(ref ep); Process(data); }
                catch (SocketException ex) { if (running && ex.SocketErrorCode!=SocketError.TimedOut && ex.SocketErrorCode!=SocketError.Interrupted) { Error=ex.Message; running=false; } }
                catch (ObjectDisposedException) { break; }
                catch (Exception) { /* A malformed datagram must not stop subsequent updates. */ }
            }
        }
        static int U16(byte[] b,int o) { return b[o] | (b[o+1]<<8); }
        static uint U32(byte[] b,int o) { return BitConverter.ToUInt32(b,o); }
        static float F32(byte[] b,int o) { float f=BitConverter.ToSingle(b,o); return Single.IsNaN(f)||Single.IsInfinity(f) ? 0 : f; }
        static int Delta(byte[] b,int o) { return U16(b,o) + b[o+2]*60000; }
        void Reset(ulong id,int fmt) {
            uid=id; format=fmt; cars=MakeCars(); trails=MakeTrails(); events.Clear(); sessionType=0; track=-1; totalLaps=0; trackLength=0; timeLeft=0;
            lapTraces=MakeLapTraces(); bestTraces=MakeLapTraces();
            traceBestMs=new int[24]; historyCount=new int[24]; historyFloor=new int[24]; historyFirst=new int[24];
            rainChance=-1; forecastMinute=0;
            sector2Start=0; sector3Start=0; lapFieldOrder=0;
            safety=0; weather=0; air=0; trackTemp=0; startLights=0; red=false; yellow=false; ended=false; hasSession=false; hasLap=false;
            yellowSectors=0; flagSafetyType=0; flag=""; flagDetail=""; flagUntil=0; redSince=0; lastRemaining=-1;
        }
        static void SetSectorBest(Car c,int sector,int ms) {
            if(ms>0 && ms<600000 && (c.SectorBest[sector]==0 || ms<c.SectorBest[sector])) c.SectorBest[sector]=ms;
        }
        static void SetBestLap(Car c,int time,int s1,int s2,int s3) {
            if(time<=0 || time>=3600000 || (c.Best>0 && time>c.Best)) return;
            c.Best=time;
            if(s1>0 && s2>0 && s3>0) c.BestLapSectors=new int[]{s1,s2,s3};
        }
        void ChangeStage(int next,int n) {
            if(sessionType==0 || sessionType==next) return;
            bool knockout=(sessionType==5 && next==6) || (sessionType==6 && next==7) ||
                          (sessionType==10 && next==11) || (sessionType==11 && next==12);
            List<Car> ordered=cars.Take(n).Where(c=>c.HasLap || c.HasParticipant)
                .OrderBy(c=>c.Eliminated?2:c.Best>0?0:1).ThenBy(c=>c.Eliminated?c.StagePlace:c.Best>0?c.Best:Int32.MaxValue)
                .ThenBy(c=>c.Position>0?c.Position:99).ToList();
            int advance=(next==7 || next==12)?10:ordered.Count-(Math.Max(0,ordered.Count-10)/2);
            if(knockout) for(int j=0;j<ordered.Count;j++) {
                Car c=ordered[j]; c.StagePlace=j+1;
                if(j>=advance) c.Eliminated=true;
            }
            for(int i=0;i<n;i++) {
                Car c=cars[i]; if(c.Best>0) c.PreviousBest=c.Best;
                c.Best=0; c.CurrentMs=0; c.CurrentSectors=new int[3]; c.SectorBest=new int[3];
                c.BestLapSectors=new int[3]; c.FinishedSectors=new int[3]; c.FinishedUntil=0;
                if(!knockout) { c.Eliminated=false; c.StagePlace=0; c.PreviousBest=0; }
                historyFloor[i]=knockout?historyCount[i]:0; historyCount[i]=0;
                lapTraces[i].Clear(); bestTraces[i].Clear(); traceBestMs[i]=0;
            }
        }
        void ReadForecast(byte[] b) {
            rainChance=-1; forecastMinute=0;
            int count=Math.Min(64,(int)b[155]), duration=U16(b,40);
            int elapsed=Math.Max(0,duration-timeLeft)/60, closest=Int32.MaxValue;
            for(int i=0;i<count;i++) {
                int o=156+8*i, type=b[o], minute=b[o+1], chance=b[o+7];
                if((type!=sessionType && type!=0) || chance>100) continue;
                int score=Math.Abs(minute-elapsed)+(type==0?1000:0);
                if(score<closest) { closest=score; rainChance=chance; forecastMinute=minute; }
            }
        }
        void AddEvent(string kind,int index,string detail,int seconds) {
            long until=Now+TimeSpan.FromSeconds(seconds).Ticks;
            foreach(RaceEvent e in events) if(e.Kind==kind && e.CarIndex==index && e.Until>until-TimeSpan.FromSeconds(2).Ticks) return;
            if (index>=0 && index<cars.Length) { cars[index].Highlight=kind; cars[index].HighlightUntil=until; }
            events.Insert(0,new RaceEvent{Kind=kind,CarIndex=index,Detail=detail,Until=until});
            if (events.Count>6) events.RemoveRange(6,events.Count-6);
        }
        void SetFlag(string name,string detail,int seconds) {
            flag=name; flagDetail=detail; flagUntil=Now+TimeSpan.FromSeconds(seconds).Ticks;
        }
        static string PenaltyReason(int type,int infringement,int seconds) {
            string[] kinds={"Drive-through","Stop-and-go","Grid penalty","Penalty reminder","Time penalty","Warning","Disqualified","Removed from start","Stop timer","Tyre regulation","Lap invalidated","Lap invalidated","Lap invalidated","Lap invalidated","Lap invalidated","Lap invalidated","Retired","Black flag timer"};
            string[] reasons={"Blocking","Wrong-way blocking","Reversing at start","Major collision","Minor collision","Collision: position not returned","Collision: positions not returned","Corner cutting","Illegal overtake","Illegal overtakes","Pit exit crossing","Ignoring blue flags","Ignoring yellow flags","Ignoring drive-through","Too many drive-throughs","Drive-through reminder","Drive-through reminder","Pit lane speeding","Pit stop too long","Tyre regulation","Too many penalties","Multiple warnings","Near disqualification","Tyre regulation","Tyre regulation","Track limits","Off track","Track limits: minor gain","Track limits: significant gain","Track limits: extreme gain","Wall riding","Flashback","Reset to track","Pit lane blocking","Jump start","Safety car collision","Safety car overtake","Safety car speed","VSC speed","Formation lap speed","Formation lap stop","Mechanical failure","Terminal damage","Safety car distance","Black flag timer","Unserved stop-and-go","Unserved drive-through","Engine component change","Gearbox change","Pit lane change","League grid penalty","Retry penalty","Illegal time gain","Mandatory pit stop","Attribute allocation"};
            string kind=type<kinds.Length?kinds[type]:"Stewards decision";
            if((type==4 || type==1 || type==8) && seconds>0 && seconds<255) kind+=" "+seconds+"s";
            return kind+(infringement<reasons.Length?" · "+reasons[infringement]:"");
        }
        static string SectorLabel(int mask) {
            List<string> parts=new List<string>();
            for(int i=0;i<3;i++) if((mask&(1<<i))!=0) parts.Add((i+1).ToString());
            return parts.Count==0?"TRACK HAZARD":(parts.Count==1?"SECTOR ":"SECTORS ")+String.Join(" & ",parts.ToArray());
        }
        public bool Process(byte[] b) {
            if (b==null || b.Length<29) return false;
            int fmt=U16(b,0), id=b[6], n=fmt==2025?22:24;
            if ((fmt!=2025 && fmt!=2026) || b[5]!=1 || id>16) return false;
            int expected=0;
            switch(id) {
                case 1: expected=fmt==2025?753:926; break;
                case 2: expected=29+57*n+2; break;
                case 3: expected=45; break;
                case 4: expected=30+(fmt==2025?57:60)*n; break;
                case 6: expected=29+(fmt==2025?60:59)*n+3; break;
                case 7: expected=29+(fmt==2025?55:59)*n; break;
                case 8: expected=30+(fmt==2025?46:46)*n; break;
                case 10: expected=29+46*n; break;
                case 11: expected=1460; break;
                case 16: expected=fmt==2026?269:0; break;
                default: return false;
            }
            if (expected==0 || b.Length!=expected) return false;
            ulong sid=BitConverter.ToUInt64(b,7);
            if (sid==0) return false;
            lock(gate) {
                if (uid!=sid || format!=fmt) Reset(sid,fmt);
                lastPacket=Now; player=b[27];
                if (id==1) {
                    int oldSafety=safety;
                    weather=b[29]; trackTemp=(sbyte)b[30]; air=(sbyte)b[31]; totalLaps=b[32]; trackLength=U16(b,33); timeLeft=U16(b,38);
                    ChangeStage(b[35],n); sessionType=b[35]; track=(sbyte)b[36]; safety=b[153]; hasSession=true;
                    float s2=F32(b,745), s3=F32(b,749);
                    if(s2>0 && s3>s2 && s3<trackLength) { sector2Start=s2; sector3Start=s3; }
                    ReadForecast(b);
                    bool oldYellow=yellow; yellow=false; yellowSectors=0;
                    int zones=Math.Min(21,(int)b[47]);
                    for(int z=0;z<zones;z++) if(b[52+5*z]==3) {
                        yellow=true;
                        float start=F32(b,48+5*z)*trackLength;
                        float end=z+1<zones?F32(b,53+5*z)*trackLength:trackLength;
                        if(sector2Start>0 && sector3Start>sector2Start && end>start) {
                            if(start<sector2Start) yellowSectors|=1;
                            if(end>sector2Start && start<sector3Start) yellowSectors|=2;
                            if(end>sector3Start) yellowSectors|=4;
                        }
                    }
                    if(oldSafety!=safety && (safety==1 || safety==2)) {
                        flagSafetyType=safety; SetFlag(safety==1?"SAFETY CAR":"VIRTUAL SAFETY CAR","DEPLOYED",7);
                        AddEvent(safety==1?"SAFETY CAR":"VIRTUAL SAFETY CAR",-1,"Race control",7);
                    }
                    if(oldSafety!=0 && safety==0 && !red) SetFlag("GREEN FLAG","TRACK CLEAR",5);
                    if(oldYellow && !yellow && safety==0 && !red) SetFlag("GREEN FLAG","TRACK CLEAR",5);
                } else if (id==4) {
                    int count=Math.Min(n,(int)b[29]), size=fmt==2025?57:60;
                    for(int i=0;i<count;i++) {
                        int o=30+i*size; Car c=cars[i];
                        bool ai=b[o]!=0;
                        c.DriverId=fmt==2025?b[o+1]:U16(b,o+1);
                        c.TeamId=fmt==2025?b[o+3]:U16(b,o+5);
                        c.MyTeam=b[o+(fmt==2025?4:7)]!=0;
                        c.Number=b[o+(fmt==2025?5:8)];
                        int colour=o+(fmt==2025?45:48);
                        c.Livery=(b[colour]<<16)|(b[colour+1]<<8)|b[colour+2];
                        int no=o+(fmt==2025?7:10), len=0;
                        while(len<32 && b[no+len]!=0) len++;
                        c.PacketName=Encoding.UTF8.GetString(b,no,len).Trim();
                        string known;
                        c.Name=ai && Names.Drivers.TryGetValue(c.DriverId,out known)?known:c.PacketName;
                        if (String.IsNullOrWhiteSpace(c.Name) && Names.Drivers.TryGetValue(c.DriverId,out known)) c.Name=known;
                        if (String.IsNullOrWhiteSpace(c.Name)) c.Name="Driver "+(i+1).ToString();
                        c.HasParticipant=true;
                    }
                    for(int i=count;i<n;i++) cars[i].HasParticipant=false;
                } else if (id==2) {
                    // The game sends driver status before grid position in some builds.
                    // Only choose the reversed layout when a value cannot be a status.
                    if(lapFieldOrder==0) for(int i=0;i<n;i++) {
                        int o=29+i*57, a=b[o+43], d=b[o+44];
                        if(a>4 && a<=24 && d<=4) { lapFieldOrder=1; break; }
                        if(d>4 && d<=24 && a<=4) { lapFieldOrder=2; break; }
                    }
                    if(lapFieldOrder==0 && sessionType>=5 && sessionType<=14) for(int i=0;i<n;i++) {
                        int o=29+i*57, a=b[o+43], d=b[o+44];
                        if(U32(b,o+4)==0 || b[o+34]!=0 || F32(b,o+20)<=0) continue;
                        if(a>=1 && a<=4 && d==0) { lapFieldOrder=2; break; }
                        if(d>=1 && d<=4 && a==0) { lapFieldOrder=1; break; }
                    }
                    bool resumed=false;
                    for(int i=0;i<n;i++) {
                        int o=29+i*57; Car c=cars[i];
                        int pos=b[o+32], lap=b[o+33], pit=b[o+34], result=b[o+45];
                        float oldDistance=c.Distance;
                        int oldPos=c.Position, oldPit=c.Pit, oldResult=c.Result, oldLap=c.Lap, oldWarnings=c.Warnings, oldStops=c.Stops, oldSector=c.Sector;
                        uint last=U32(b,o);
                        if(c.HasLap && oldLap>0 && lap>oldLap) {
                            int s1=c.CurrentSectors[0], s2=c.CurrentSectors[1], s3=(int)last-s1-s2;
                            if(c.Invalid==0 && last>0 && last<3600000) {
                                bool best=c.Best==0 || last<=c.Best;
                                if(best && lapTraces[i].Complete(trackLength)) {
                                    bestTraces[i].CopyFrom(lapTraces[i]); traceBestMs[i]=(int)last;
                                }
                                if(s1>0 && s2>0 && s3>0) {
                                    c.FinishedSectors=new int[]{s1,s2,s3}; c.FinishedUntil=Now+TimeSpan.FromSeconds(3).Ticks;
                                    SetSectorBest(c,2,s3);
                                }
                                SetBestLap(c,(int)last,s1,s2,s3);
                            }
                            c.CurrentSectors=new int[3]; lapTraces[i].Clear();
                        }
                        c.Last=last<3600000?(int)last:0; c.Position=pos; c.Lap=lap; c.Pit=pit; c.Stops=b[o+35]; c.Sector=b[o+36];
                        c.Invalid=b[o+37]; c.Penalties=b[o+38]; c.Warnings=b[o+39];
                        c.Grid=b[o+(lapFieldOrder==2?44:43)]; c.DriverStatus=b[o+(lapFieldOrder==2?43:44)]; c.Result=result;
                        uint current=U32(b,o+4); c.CurrentMs=current<3600000?(int)current:0;
                        c.FrontMs=Delta(b,o+14); c.LeaderMs=Delta(b,o+17); c.Distance=F32(b,o+20); c.TotalDistance=F32(b,o+24);
                        c.Flying=c.DriverStatus==1;
                        if(c.Flying && c.Result==2 && c.Distance>oldDistance+.5f && c.Speed>80) resumed=true;
                        if(!c.Eliminated && c.Invalid==0 && c.Flying) {
                            int s1=Delta(b,o+8), s2=Delta(b,o+11);
                            if(c.Sector>=1 && s1>0) { c.CurrentSectors[0]=s1; SetSectorBest(c,0,s1); }
                            if(c.Sector>=2 && s2>0) { c.CurrentSectors[1]=s2; SetSectorBest(c,1,s2); }
                            lapTraces[i].Add(c.Distance,c.CurrentMs);
                        }
                        if(sector2Start<=0 && oldSector==0 && c.Sector==1 && c.Distance>0 && (trackLength==0 || c.Distance<trackLength)) sector2Start=c.Distance;
                        if(sector3Start<=0 && oldSector==1 && c.Sector==2 && c.Distance>0 && (trackLength==0 || c.Distance<trackLength)) sector3Start=c.Distance;
                        if(c.HasLap && oldPos>0 && pos>0 && oldPos!=pos && sessionType>=15 && sessionType<=17 && result==2) {
                            c.PreviousPosition=oldPos; c.Highlight=pos<oldPos?"GAIN":"LOSS"; c.HighlightUntil=Now+TimeSpan.FromSeconds(4).Ticks;
                        }
                        if(c.HasLap && oldPit==0 && pit>0 && result==2) AddEvent("PIT LANE",i,"Entering pit lane",4);
                        if(c.HasLap && c.Stops>oldStops && result==2) {
                            int stopMs=U16(b,o+49);
                            if(stopMs>0 && stopMs<60000) { c.PitStopMs=stopMs; c.PitStopUntil=Now+TimeSpan.FromSeconds(7).Ticks; }
                            AddEvent("PIT STOP",i,stopMs>100?(stopMs/1000.0).ToString("0.0",CultureInfo.InvariantCulture)+"s":"Stop "+c.Stops,5);
                        }
                        if(c.HasLap && oldPit>0 && pit==0 && result==2) {
                            c.PitExitUntil=Now+TimeSpan.FromSeconds(1.5).Ticks;
                            int stopMs=U16(b,o+49);
                            if(stopMs>0 && stopMs<60000) {
                                c.PitStopMs=stopMs; c.PitStopUntil=Now+TimeSpan.FromSeconds(6).Ticks;
                            }
                            AddEvent("PIT EXIT",i,"Back on track",3);
                        }
                        if(pit>0 || result!=2) c.PitExitUntil=0;
                        if(c.DriverStatus==4 && c.PitExitUntil>0 && c.PitExitUntil-Now<TimeSpan.FromSeconds(1).Ticks) c.PitExitUntil=0;
                        if(c.HasLap && result==3 && oldResult!=3) c.Notice="FINISHED";
                        if(c.HasLap && c.Warnings>oldWarnings && result==2) {
                            c.Notice="WARNING"; c.NoticeUntil=Now+TimeSpan.FromSeconds(5).Ticks;
                            AddEvent("WARNING",i,"Race control warning",5);
                        }
                        if(c.HasLap && oldResult==2 && (result==4 || result==5 || result==7)) AddEvent(result==5?"DISQUALIFIED":"RETIRED",i,"Car out of session",7);
                        c.HasLap=pos>0 || lap>0 || result>=2;
                    }
                    hasLap=true;
                    if(red && redSince>0 && Now-redSince>TimeSpan.FromSeconds(3).Ticks && resumed) {
                        red=false; SetFlag("GREEN FLAG","TRACK CLEAR",5);
                    }
                    if(sessionType>=15 && sessionType<=17 && totalLaps>0) {
                        Car first=cars.Take(n).FirstOrDefault(c=>c.Position==1 && c.HasLap);
                        if(first!=null && first.Lap>0) {
                            int remaining=totalLaps-first.Lap+1;
                            if(remaining!=lastRemaining && (remaining==10 || remaining==5 || remaining==3 || remaining==2 || remaining==1)
                                && !red && safety==0 && !yellow)
                                SetFlag(remaining+" "+(remaining==1?"LAP":"LAPS")+" LEFT","",5);
                            lastRemaining=remaining;
                        }
                    }
                    if(sessionType>=15 && sessionType<=17) UpdateEstimatedGaps(F32(b,15),n);
                } else if (id==6) {
                    int size=fmt==2025?60:59;
                    for(int i=0;i<n;i++) { int o=29+i*size; Car c=cars[i]; c.Speed=U16(b,o); c.Drs=b[o+18]!=0; c.HasTelemetry=true; }
                } else if (id==7) {
                    int size=fmt==2025?55:59;
                    for(int i=0;i<n;i++) {
                        int o=29+i*size; Car c=cars[i]; c.Tyre=b[o+26]; c.TyreAge=b[o+27];
                        float energy=F32(b,o+37); c.ErsPct=energy>0 && energy<=4200000 ? Math.Min(100,(int)Math.Round(energy/40000)) : -1;
                        c.FiaFlag=(sbyte)b[o+28]; c.HasStatus=true;
                    }
                } else if (id==10) {
                    for(int i=0;i<n;i++) { int o=29+i*46; float w=0; for(int j=0;j<4;j++) w+=Math.Max(0,Math.Min(100,F32(b,o+j*4))); cars[i].Wear=w/4; cars[i].HasDamage=true; }
                } else if (id==11) {
                    int index=b[29], count=b[30];
                    if(index<n && count>0 && count<=100 && !cars[index].Eliminated) {
                        Car c=cars[index]; int first=(int)U32(b,36);
                        if(historyFloor[index]>0 && historyFirst[index]!=first && first>0) historyFloor[index]=0;
                        if(count<historyFloor[index]) historyFloor[index]=0;
                        historyCount[index]=count; historyFirst[index]=first;
                        for(int j=historyFloor[index];j<count;j++) {
                            int o=36+j*14; uint time=U32(b,o);
                            int flags=b[o+13], s1=Delta(b,o+4), s2=Delta(b,o+7), s3=Delta(b,o+10);
                            if((flags&2)!=0) SetSectorBest(c,0,s1);
                            if((flags&4)!=0) SetSectorBest(c,1,s2);
                            if((flags&8)!=0) SetSectorBest(c,2,s3);
                            if((flags&1)!=0 && time>0 && time<3600000) SetBestLap(c,(int)time,s1,s2,s3);
                        }
                    }
                } else if (id==8) {
                    int count=Math.Min(n,(int)b[29]), size=(b.Length-30)/n;
                    for(int i=0;i<count;i++) { int o=30+i*size; Car c=cars[i]; if(b[o]>0) c.Position=b[o]; c.Stops=b[o+4]; c.Result=b[o+5]; uint t=U32(b,o+7); if(t>0 && t<3600000) c.Best=(int)t; }
                    ended=true;
                } else if (id==16) {
                    for(int i=0;i<n;i++) {
                        int o=29+i*10; Car c=cars[i]; c.Aero=b[o]!=0; c.Overtake=b[o+5]!=0;
                        c.Regulations2026=b[o+8]!=0; c.WrongWay=b[o+9]!=0;
                    }
                } else if (id==3) {
                    string code=Encoding.ASCII.GetString(b,29,4); int idx=b[33];
                    if(code=="FTLP") { float sec=F32(b,34); if(idx<n && sec>0 && sec<3600) { int ms=(int)Math.Round(sec*1000); SetBestLap(cars[idx],ms,0,0,0); AddEvent("FASTEST LAP",idx,FormatTime(ms),6); } }
                    else if(code=="RTMT" && idx<n) AddEvent(b[34]==2?"FINISHED":"RETIRED",idx,b[34]==2?"Finished":"Result status "+b[34],7);
                    else if(code=="PENA") {
                        int who=b[35], type=b[33], reason=b[34];
                        if(who<n && type<=17) {
                            string kind=type==5 || type==3?"WARNING":type>=10 && type<=15?"LAP INVALID":"PENALTY";
                            cars[who].PenaltyType=type; cars[who].Infringement=reason;
                            cars[who].Notice=kind; cars[who].NoticeUntil=Now+TimeSpan.FromSeconds(7).Ticks;
                            AddEvent(kind,who,PenaltyReason(type,reason,b[37]),7);
                        }
                    }
                    else if(code=="OVTK" && idx<n && b[34]<n) AddEvent("OVERTAKE",idx,"Passed "+(cars[b[34]].Name==""?"car "+(b[34]+1):cars[b[34]].Name),4);
                    else if(code=="COLL" && idx<n) AddEvent("CONTACT",idx,b[35]<=2?new string[]{"Minor contact","Contact","Heavy contact"}[b[35]]:"On-track contact",5);
                    else if(code=="DRSE") AddEvent("DRS ENABLED",-1,"DRS available",4);
                    else if(code=="DRSD") AddEvent("DRS DISABLED",-1,"DRS unavailable",4);
                    else if(code=="TMPT" && idx<n) AddEvent("TEAMMATE IN PIT",idx,"Pit stop",4);
                    else if(code=="DTSV" && idx<n) AddEvent("PENALTY SERVED",idx,"Drive-through",5);
                    else if(code=="SGSV" && idx<n) AddEvent("PENALTY SERVED",idx,"Stop-and-go",5);
                    else if(code=="SPTP" && idx<n && b[38]!=0) {
                        float speed=F32(b,34); if(speed>0 && speed<600) AddEvent("SPEED TRAP",idx,Math.Round(speed)+" km/h",5);
                    }
                    else if(code=="SCAR") {
                        int type=b[33], phase=b[34]; flagSafetyType=type;
                        if(phase==0 && (type==1 || type==2)) SetFlag(type==1?"SAFETY CAR":"VIRTUAL SAFETY CAR","DEPLOYED",7);
                        else if(phase==1 && (type==1 || type==2)) SetFlag(type==1?"SAFETY CAR ENDING":"VSC ENDING","RETURNING TO PITS",7);
                        else if(phase==2 || phase==3) { red=false; SetFlag("GREEN FLAG","TRACK CLEAR",5); AddEvent("RACING",-1,"Session resumed",4); }
                    }
                    else if(code=="RDFL") { red=true; redSince=Now; SetFlag("RED FLAG","SESSION STOPPED",30); AddEvent("RED FLAG",-1,"Session stopped",10); }
                    else if(code=="CHQF") { SetFlag("CHEQUERED FLAG","SESSION COMPLETE",8); AddEvent("CHEQUERED FLAG",-1,"Session complete",8); }
                    else if(code=="RCWN" && idx<n) AddEvent("WINNER",idx,"Race winner",10);
                    else if(code=="FLBK") { events.Clear(); for(int i=0;i<n;i++) { cars[i].HighlightUntil=0; cars[i].Best=0; cars[i].CurrentSectors=new int[3]; cars[i].SectorBest=new int[3]; cars[i].BestLapSectors=new int[3]; trails[i].Clear(); lapTraces[i].Clear(); bestTraces[i].Clear(); traceBestMs[i]=0; } AddEvent("FLASHBACK",-1,"Timeline rewound",4); ended=false; red=false; }
                    else if(code=="STLG") startLights=Math.Min(5,(int)b[33]);
                    else if(code=="LGOT") { startLights=0; red=false; SetFlag("GREEN FLAG","TRACK CLEAR",4); AddEvent("LIGHTS OUT",-1,"Session started",4); }
                    else if(code=="SEND") ended=true;
                    else if(code=="SSTA") { ended=false; red=false; flag=""; flagUntil=0; }
                }
            }
            return true;
        }
        void UpdateEstimatedGaps(float time,int n) {
            if(time<=0 || time>86400) return;
            Car leader=null;
            for(int i=0;i<n;i++) {
                Car c=cars[i]; c.EstimatedFrontMs=0; c.EstimatedLeaderMs=0;
                if(c.HasLap && (c.Result==2 || c.Result==3)) trails[i].Add(time,c.TotalDistance);
                if(c.Position==1 && c.HasLap) leader=c;
            }
            if(leader==null) return;
            for(int i=0;i<n;i++) {
                Car c=cars[i]; if(!c.HasLap || c.Position<=1 || c.Result!=2) continue;
                float crossing;
                if(trails[leader.Index].TimeAt(c.TotalDistance,out crossing)) {
                    float ms=(time-crossing)*1000;
                    if(ms>0 && ms<300000) c.EstimatedLeaderMs=(int)Math.Round(ms);
                }
                for(int j=0;j<n;j++) if(cars[j].Position==c.Position-1 && cars[j].HasLap) {
                    if(trails[j].TimeAt(c.TotalDistance,out crossing)) {
                        float ms=(time-crossing)*1000;
                        if(ms>0 && ms<300000) c.EstimatedFrontMs=(int)Math.Round(ms);
                    }
                    break;
                }
            }
        }
        int ReferenceTime(Car leader,float distance) {
            int sampled;
            if(traceBestMs[leader.Index]==leader.Best && bestTraces[leader.Index].TimeAt(distance,out sampled)) return sampled;
            int a=leader.BestLapSectors[0], b=leader.BestLapSectors[1];
            if(a<=0 || b<=0 || leader.Best<=a+b || sector2Start<=0 || sector3Start<=sector2Start || trackLength<=sector3Start) return 0;
            if(distance<0 || distance>trackLength) return 0;
            if(distance<=sector2Start) return (int)(a*distance/sector2Start);
            if(distance<=sector3Start) return a+(int)(b*(distance-sector2Start)/(sector3Start-sector2Start));
            return a+b+(int)((leader.Best-a-b)*(distance-sector3Start)/(trackLength-sector3Start));
        }
        void UpdateLive(RaceView v) {
            if(!v.Qualifying) return;
            Car leader=cars.Where(c=>!c.Eliminated && c.Best>0).OrderBy(c=>c.Best).FirstOrDefault();
            if(leader==null) return;
            foreach(Car c in v.Cars) {
                if(c.Eliminated || !c.Flying || c.Invalid!=0 || c.CurrentMs<=0) continue;
                int reference=ReferenceTime(leader,c.Distance);
                if(reference<=0) continue;
                int delta=c.CurrentMs-reference;
                if(Math.Abs(delta)>120000) continue;
                c.LiveDeltaMs=delta; c.ProjectedMs=leader.Best+delta;
            }
        }
        public static string FormatTime(int ms) {
            if(ms<=0) return "—";
            return (ms/60000).ToString()+":"+((ms/1000)%60).ToString("00")+"."+(ms%1000).ToString("000");
        }
        public RaceView Snapshot() {
            lock(gate) {
                RaceView v=new RaceView{Format=format,SessionType=sessionType,Track=track,TotalLaps=totalLaps,TrackLength=trackLength,TimeLeft=timeLeft,
                    Safety=safety,Weather=weather,AirTemp=air,TrackTemp=trackTemp,RainChance=rainChance,ForecastMinute=forecastMinute,
                    StartLights=startLights,Player=player,Red=red,Yellow=yellow,Ended=ended,HasSession=hasSession,HasLap=hasLap,LastPacket=lastPacket,SessionId=uid};
                v.YellowSectors=yellowSectors; v.FlagSafetyType=flagSafetyType; v.Flag=flag; v.FlagDetail=flagDetail; v.FlagUntil=flagUntil;
                List<Car> list=new List<Car>();
                foreach(Car c in cars) if(c.HasParticipant || c.HasLap) { Car copy=c.Copy(); copy.Player=c.Index==player; list.Add(copy); }
                v.Cars=list.ToArray(); UpdateLive(v); foreach(RaceEvent e in events) if(e.Until>Now) v.Events.Add(e.Copy());
                return v;
            }
        }
    }
}
