using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Text;

namespace ScumMiniMap {
    // Optional marker identities keep the encrypted v3 transport interoperable.
    // Older clients show ordinary named markers; newer clients also understand
    // ping expiry and route ordering. No new relay messages or services are used.
    internal sealed class SharedZonePolygon {
        internal string Id,Name,Owner,OwnerId;
        internal int Argb,FillArgb;
        internal double[] Xs,Ys;
    }
    internal sealed class SquadState {
        internal const int PingSeconds=60,MaximumStops=16,MaximumZoneVertices=36;
        const string ZonePrefix="5A4F4E45";
        readonly Func<DateTime> clock;
        readonly Dictionary<string,DateTime> firstPings=new Dictionary<string,DateTime>(StringComparer.Ordinal);
        readonly List<SharedMapMarker> pings=new List<SharedMapMarker>();
        readonly List<SharedMapMarker> stops=new List<SharedMapMarker>();
        DateTime lastPing=DateTime.MinValue;
        string route=Guid.NewGuid().ToString("N");
        internal bool Shared { get;private set; }
        internal SquadState(Func<DateTime> clock=null) { this.clock=clock??(()=>DateTime.UtcNow); }
        internal static bool IsPing(SharedMapMarker m) { return m!=null&&m.Id!=null&&m.Id.StartsWith("50494E47",StringComparison.Ordinal)&&m.Id.Length==64; }
        internal static bool IsStop(SharedMapMarker m) { return m!=null&&m.Id!=null&&m.Id.Length==64&&(m.Id.StartsWith("524F5554",StringComparison.Ordinal)||m.Id.StartsWith("534F4C4F",StringComparison.Ordinal)||m.Id.StartsWith("53485244",StringComparison.Ordinal))&&StopIndex(m)<MaximumStops; }
        internal static bool IsShared(SharedMapMarker m) { return IsStop(m)&&!m.Id.StartsWith("534F4C4F",StringComparison.Ordinal); }
        string StopId(int index,string identity=null) { return (Shared?"53485244":"534F4C4F")+route+index.ToString("X2")+(identity??Guid.NewGuid().ToString("N").Substring(0,22)); }
        internal void SetShared(bool shared) { Shared=shared;for(int i=0;i<stops.Count;i++)stops[i].Id=StopId(i,stops[i].Id.Substring(42)); }
        internal static int StopIndex(SharedMapMarker m) { int value;return m!=null&&m.Id!=null&&m.Id.Length==64&&int.TryParse(m.Id.Substring(40,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value)?value:int.MaxValue; }
        internal static string RouteKey(SharedMapMarker m) { return (m.OwnerId??"")+":"+m.Id.Substring(8,32); }
        internal bool Ping(int kind,string name,double x,double y) {
            if(kind<0||kind>2||clock()-lastPing<TimeSpan.FromSeconds(2))return false;
            var m=new SharedMapMarker { Id="50494E47"+kind.ToString("X2")+Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N").Substring(0,22),Name=name,X=x,Y=y };
            if(!SharedMapMarker.Valid(m))return false;lastPing=clock();pings.RemoveAll(p=>!Alive(p,"local"));
            if(pings.Count>=8)pings.RemoveAt(0);pings.Add(m);firstPings["local:"+m.Id]=clock();return true;
        }
        bool Alive(SharedMapMarker m,string owner) {
            string key=owner+":"+m.Id;DateTime first;
            if(!firstPings.TryGetValue(key,out first)) {
                string prefix=owner+":";
                var now=clock();
                int ownerCount=0;foreach(var entry in firstPings)if(entry.Key.StartsWith(prefix,StringComparison.Ordinal)&&now-entry.Value<TimeSpan.FromSeconds(PingSeconds)&&now>=entry.Value)ownerCount++;
                if(ownerCount>=32)return false;
                if(firstPings.Count>=2048) {
                    foreach(var expired in firstPings.Where(p=>clock()-p.Value>=TimeSpan.FromSeconds(PingSeconds)).Select(p=>p.Key).ToArray())firstPings.Remove(expired);
                    if(firstPings.Count>=2048)return false;
                }
                firstPings[key]=first=clock();
            }
            return clock()-first<TimeSpan.FromSeconds(PingSeconds)&&clock()>=first;
        }
        internal SharedMapMarker[] Receive(IEnumerable<SharedMapMarker> markers,bool copy=true) {
            foreach(var key in firstPings.Where(p=>clock()-p.Value>TimeSpan.FromMinutes(5)).Select(p=>p.Key).ToArray())firstPings.Remove(key);
            return markers.Where(SharedMapMarker.Valid).Where(m=>!IsPing(m)||Alive(m,m.OwnerId??"")).Select(m=>copy?m.Copy():m).ToArray();
        }
        internal SharedMapMarker[] Local() {
            pings.RemoveAll(p=>!Alive(p,"local"));return pings.Concat(stops).Select(m=>m.Copy()).ToArray();
        }
        internal SharedMapMarker[] Stops { get { return stops.Select(m=>m.Copy()).ToArray(); } }
        internal bool AddStop(string name,double x,double y) {
            if(stops.Count>=MaximumStops)return false;
            var m=new SharedMapMarker { Id=StopId(stops.Count),Name=name,X=x,Y=y };
            if(!SharedMapMarker.Valid(m))return false;stops.Add(m);return true;
        }
        internal void ClearRoute() { stops.Clear();route=Guid.NewGuid().ToString("N"); }
        internal void RemoveLast() { if(stops.Count>0)stops.RemoveAt(stops.Count-1); }
        internal bool RemoveStop(string id) {
            int index=stops.FindIndex(m=>m.Id==id);if(index<0)return false;stops.RemoveAt(index);
            for(int i=0;i<stops.Count;i++)stops[i].Id=StopId(i,stops[i].Id.Substring(42));return true;
        }
        internal static SharedMapMarker[][] Routes(IEnumerable<SharedMapMarker> markers) {
            return markers.Where(IsStop).GroupBy(RouteKey).Select(g=>g.OrderBy(StopIndex).Take(MaximumStops).ToArray()).Where(g=>g.Select(StopIndex).SequenceEqual(Enumerable.Range(0,g.Length))).ToArray();
        }
        static bool HexByte(string id,int offset,out int value) {
            return int.TryParse(id.Substring(offset,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value);
        }
        static bool HexInt(string id,int offset,out int value) {
            uint raw;bool ok=uint.TryParse(id.Substring(offset,8),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out raw);value=unchecked((int)raw);return ok;
        }
        internal static bool IsZone(SharedMapMarker m) {
            if(m==null||m.Id==null||m.Id.Length!=64||!m.Id.StartsWith(ZonePrefix,StringComparison.Ordinal)||!m.Id.All(Uri.IsHexDigit))return false;
            int idx,cnt;return HexByte(m.Id,40,out idx)&&HexByte(m.Id,42,out cnt)&&cnt>=2&&cnt<=MaximumZoneVertices&&idx>=0&&idx<cnt;
        }
        internal static int ZoneVertexIndex(SharedMapMarker m) { int idx;return m!=null&&m.Id!=null&&m.Id.Length==64&&HexByte(m.Id,40,out idx)?idx:int.MaxValue; }
        internal static int ZoneVertexCount(SharedMapMarker m) { int cnt;return m!=null&&m.Id!=null&&m.Id.Length==64&&HexByte(m.Id,42,out cnt)?cnt:0; }
        internal static string ZoneKey(SharedMapMarker m) { return (m.OwnerId??"")+":"+m.Id.Substring(8,16)+":"+m.Id.Substring(44,16); }
        internal static SharedMapMarker[] EncodeZone(string keyHex16,string layerHex16,string name,int argb,int fillArgb,double[] xs,double[] ys,int maximumVertices=MaximumZoneVertices) {
            if(xs==null||ys==null||xs.Length!=ys.Length||xs.Length<2||string.IsNullOrEmpty(keyHex16)||keyHex16.Length<16||string.IsNullOrEmpty(layerHex16)||layerHex16.Length<16)return new SharedMapMarker[0];
            string cleanName=new string((name??"").Where(c=>!char.IsControl(c)).ToArray()).Trim();
            if(cleanName.Length==0)cleanName="Zone";
            if(cleanName.Length>96)cleanName=cleanName.Substring(0,96);
            int count=Math.Min(xs.Length,Math.Max(2,Math.Min(maximumVertices,MaximumZoneVertices)));
            string head=ZonePrefix+keyHex16.Substring(0,16).ToUpperInvariant()+unchecked((uint)argb).ToString("X8",CultureInfo.InvariantCulture)+unchecked((uint)fillArgb).ToString("X8",CultureInfo.InvariantCulture);
            string tail=count.ToString("X2",CultureInfo.InvariantCulture)+layerHex16.Substring(0,16).ToUpperInvariant()+"0000";
            var encoded=new List<SharedMapMarker>(count);
            for(int i=0;i<count;i++) {
                int src=count==xs.Length?i:(i*xs.Length)/count;
                var marker=new SharedMapMarker { Id=head+i.ToString("X2",CultureInfo.InvariantCulture)+tail,Name=cleanName,X=xs[src],Y=ys[src] };
                if(!SharedMapMarker.Valid(marker))return new SharedMapMarker[0];
                encoded.Add(marker);
            }
            return encoded.ToArray();
        }
        internal static SharedZonePolygon[] SharedZones(IEnumerable<SharedMapMarker> markers) {
            if(markers==null)return new SharedZonePolygon[0];
            var result=new List<SharedZonePolygon>();
            foreach(var group in markers.Where(IsZone).GroupBy(ZoneKey)) {
                var ordered=group.OrderBy(ZoneVertexIndex).Take(MaximumZoneVertices).ToArray();
                int count=ZoneVertexCount(ordered[0]);
                if(ordered.Length!=count||!ordered.Select(ZoneVertexIndex).SequenceEqual(Enumerable.Range(0,count)))continue;
                int argb,fillArgb;if(!HexInt(ordered[0].Id,24,out argb)||!HexInt(ordered[0].Id,32,out fillArgb))continue;
                result.Add(new SharedZonePolygon {
                    Id=ZoneKey(ordered[0]),Name=ordered[0].Name,Owner=ordered[0].Owner,OwnerId=ordered[0].OwnerId,
                    Argb=argb,FillArgb=fillArgb,Xs=ordered.Select(m=>m.X).ToArray(),Ys=ordered.Select(m=>m.Y).ToArray()
                });
            }
            return result.ToArray();
        }
    }
    internal sealed class MapPreset {
        internal string Name,Map,Categories,ZoneLayers,Zones;
        internal bool Grid,Waypoints,History,Labels,ShowZones,Poi,Rotate,Cluster;
        internal int Opacity;
        internal float Zoom;
        internal int TacticalOpacity;
        internal float TacticalZoom=1;
    }
    internal static class MapPresetFile {
        const int MaximumBytes=262144;
        static void Validate(MapPreset p) {
            if(p==null||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>64||p.Map==null||p.Categories==null||p.ZoneLayers==null||p.Zones==null
                ||p.Opacity<30||p.Opacity>100||float.IsNaN(p.Zoom)||p.Zoom<1||p.Zoom>100
                ||p.TacticalOpacity<0||p.TacticalOpacity>100||float.IsNaN(p.TacticalZoom)||p.TacticalZoom<1||p.TacticalZoom>100)
                throw new InvalidDataException("Invalid map preset.");
        }
        internal static string Recover(string file) {
            // Copy first. If either copy or atomic reset fails, the original remains recoverable.
            string backup=file+".recovery-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".bak";
            File.Copy(file,backup,false);
            Save(file,new MapPreset[0]);return backup;
        }
        internal static MapPreset[] Load(string file) {
            if(!File.Exists(file))return new MapPreset[0];if(new FileInfo(file).Length>MaximumBytes)throw new InvalidDataException();
            using(var r=new BinaryReader(File.OpenRead(file),Encoding.UTF8)) {
                int version=r.ReadInt32();if(version!=1&&version!=2)throw new InvalidDataException();int count=r.ReadInt32();if(count<0||count>24)throw new InvalidDataException();var list=new List<MapPreset>();
                for(int i=0;i<count;i++) {
                    var p=new MapPreset { Name=r.ReadString(),Map=r.ReadString(),Categories=r.ReadString(),ZoneLayers=r.ReadString(),Zones=r.ReadString(),Grid=r.ReadBoolean(),Waypoints=r.ReadBoolean(),History=r.ReadBoolean(),Labels=r.ReadBoolean(),ShowZones=r.ReadBoolean(),Poi=r.ReadBoolean(),Rotate=r.ReadBoolean(),Cluster=r.ReadBoolean(),Opacity=r.ReadInt32(),Zoom=r.ReadSingle() };
                    if(version>=2) { p.TacticalOpacity=r.ReadInt32();p.TacticalZoom=r.ReadSingle(); }
                    Validate(p);list.Add(p);
                }
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();return list.ToArray();
            }
        }
        internal static void Save(string file,IEnumerable<MapPreset> presets) {
            var values=presets.ToArray();if(values.Length>24)throw new InvalidOperationException();foreach(var p in values)Validate(p);
            file=Path.GetFullPath(file);Directory.CreateDirectory(Path.GetDirectoryName(file));string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    using(var w=new BinaryWriter(stream,Encoding.UTF8,true)) { w.Write(2);w.Write(values.Length);foreach(var p in values) { w.Write(p.Name);w.Write(p.Map);w.Write(p.Categories);w.Write(p.ZoneLayers);w.Write(p.Zones);w.Write(p.Grid);w.Write(p.Waypoints);w.Write(p.History);w.Write(p.Labels);w.Write(p.ShowZones);w.Write(p.Poi);w.Write(p.Rotate);w.Write(p.Cluster);w.Write(p.Opacity);w.Write(p.Zoom);w.Write(p.TacticalOpacity);w.Write(p.TacticalZoom); }w.Flush(); }
                    // Never replace readable presets with a file the loader rejects.
                    if(stream.Length>MaximumBytes)throw new InvalidDataException("Map presets exceed the size limit.");
                    stream.Flush(true);
                }
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            } finally {
                if(File.Exists(temp))File.Delete(temp);
            }
        }
    }
}
