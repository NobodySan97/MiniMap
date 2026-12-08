using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace ScumMiniMap {
    public static class DestinationSearch {
        static string Decompose(string value) {
            try { return value.Normalize(NormalizationForm.FormD); }
            catch(ArgumentException) {
                // Normalize valid scalars individually so malformed pasted text
                // and noncharacters cannot break live search. Keep the fast path above.
                var valid=new StringBuilder(value.Length);
                for(int i=0;i<value.Length;i++) {
                    int length=char.IsHighSurrogate(value[i])&&i+1<value.Length&&char.IsLowSurrogate(value[i+1])?2:1;
                    try { valid.Append(value.Substring(i,length).Normalize(NormalizationForm.FormD)); }
                    catch(ArgumentException) { valid.Append(' '); }
                    i+=length-1;
                }
                return valid.ToString();
            }
        }
        static readonly Regex MultiSpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);
        static readonly Regex NearestRegex = new Regex(@"\b(nearest|near|cerca|cercano|cercana)\b", RegexOptions.Compiled);
        static readonly Regex FactionOnlyRegex = new Regex(@"\b(factions?|faccion(es)?)\b", RegexOptions.Compiled);
        static readonly Regex GridRegex = new Regex(@"\b[dcbaz]\s*[0-4]\b", RegexOptions.Compiled);
        static readonly Regex FillerWordsRegex = new Regex(@"\b(grid|sector|square|in|near|nearest|cuadricula|en|cerca|cercano|cercana)\b", RegexOptions.Compiled);
        [ThreadStatic] static int[] edPrev2, edPrev1, edCurr;

        internal static string Normalize(string value) {
            if(string.IsNullOrEmpty(value)) return string.Empty;
            string decomposed=Decompose(value);
            StringBuilder text=new StringBuilder(decomposed.Length);
            bool lastSpace=true;
            foreach(char c in decomposed) {
                if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark) continue;
                if(char.IsLetterOrDigit(c)) {
                    text.Append(char.ToLowerInvariant(c));
                    lastSpace=false;
                } else if(!lastSpace) {
                    text.Append(' ');
                    lastSpace=true;
                }
            }
            if(text.Length>0 && text[text.Length-1]==' ') text.Length--;
            return text.ToString();
        }
        static string Alias(string word) {
            switch(word) {
                case "airport": case "aeropuerto": case "aerodromo": return "airfield";
                case "gas": case "petrol": case "nafta": case "combustible": case "estacion": return "fuel";
                case "harbor": case "puerto": return "harbour";
                case "trader": case "traders": case "comerciante": case "comerciantes": case "vendor": case "vendors": case "trade": case "safezone": case "puesto": return "outpost";
                default:return word;
            }
        }
        static readonly string[] TraderSynonyms = new string[] {
            "trader", "traders", "outpost", "outposts", "comerciante", "comerciantes", "vendor", "vendors", "safezone", "puesto"
        };
        static bool IsTraderToken(string token, out int dist) {
            dist = 1000;
            if(string.IsNullOrEmpty(token) || token.Length < 3) return false;
            foreach(string syn in TraderSynonyms) {
                if(token == syn) { dist = 0; return true; }
                if(syn.StartsWith(token, StringComparison.Ordinal) && token.Length >= 4) { dist = 1; return true; }
                int ed = EditDistance(token, syn);
                if(ed <= (token.Length >= 7 ? 2 : 1)) {
                    if(ed < dist) dist = ed;
                }
            }
            return dist <= 2;
        }
        public static string Sector(PointF p) {
            double worldX=617718-p.X*1521618, worldY=618618-p.Y*1523618;
            int col=Math.Max(0,Math.Min(4,(int)Math.Floor((617505-worldX)/304132)));
            int row=Math.Max(0,Math.Min(4,(int)Math.Floor((617953-worldY)/304356)));
            return "DCBAZ"[row].ToString()+(4-col);
        }
        static int EditDistance(string a,string b) {
            int cols=b.Length+1;
            if(edPrev2==null || edPrev2.Length<cols) {
                int cap=Math.Max(cols, 128);
                edPrev2=new int[cap]; edPrev1=new int[cap]; edCurr=new int[cap];
            }
            int[] prev2=edPrev2, prev1=edPrev1, curr=edCurr;
            for(int j=0;j<=b.Length;j++) prev1[j]=j;
            for(int i=1;i<=a.Length;i++) {
                curr[0]=i;
                char ai=a[i-1];
                for(int j=1;j<=b.Length;j++) {
                    char bj=b[j-1];
                    int cost=Math.Min(Math.Min(prev1[j]+1, curr[j-1]+1), prev1[j-1]+(ai==bj?0:1));
                    if(i>1 && j>1 && ai==b[j-2] && a[i-2]==bj) cost=Math.Min(cost, prev2[j-2]+1);
                    curr[j]=cost;
                }
                int[] tmp=prev2; prev2=prev1; prev1=curr; curr=tmp;
            }
            edPrev2=prev2; edPrev1=prev1; edCurr=curr;
            return prev1[b.Length];
        }
        static int Rank(string name,string query,string[] queryTokens=null) {
            if(query.Length==0)return 0;
            if(name==query)return 0;
            if(name.StartsWith(query,StringComparison.Ordinal))return 10;
            if(name.IndexOf(query,StringComparison.Ordinal)>=0)return 20;
            string[] words=name.Split(' '); int total=30;
            bool isOutpostZone = name.IndexOf("outpost", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("puesto", StringComparison.OrdinalIgnoreCase) >= 0;
            string[] tokens=queryTokens ?? query.Split(' ');
            foreach(string token in tokens) {
                int best=1000;
                int traderDist;
                if(isOutpostZone && IsTraderToken(token, out traderDist)) {
                    best = Math.Min(best, 4 + traderDist);
                }
                foreach(string word in words) {
                    if(word==token) best=0;
                    else if(word.StartsWith(token,StringComparison.Ordinal)) best=Math.Min(best,2);
                    else if(Alias(word)==Alias(token)) best=Math.Min(best,4);
                    else if(token.Length>=4 && word.Length<=80 && Math.Abs(token.Length-word.Length)<=2) {
                        int distance=EditDistance(token,word);
                        if(distance<=(token.Length>=7?2:1)) best=Math.Min(best,10+distance);
                    }
                }
                if(best==1000)return -1;
                total+=best;
            }
            return total;
        }
        public static double Metres(PointF a,PointF b) {
            double x=(a.X-b.X)*15216.18,y=(a.Y-b.Y)*15236.18; return Math.Sqrt(x*x+y*y);
        }
        public static string Distance(double metres) { return metres>=1000?(metres/1000).ToString("F1",CultureInfo.InvariantCulture)+" km":Math.Round(metres).ToString(CultureInfo.InvariantCulture)+" m"; }
        sealed class Match { internal MapZone Zone; internal int Score,Index; internal double Distance; }
        public static List<MapZone> Find(List<MapZone> places,string query,PointF? origin) {
            string filter=Normalize(query); bool nearest=NearestRegex.IsMatch(filter) && origin.HasValue; List<MapZone> result=new List<MapZone>();
            if(filter.Length>120)return result;
            bool factionOnly=FactionOnlyRegex.IsMatch(filter);
            if(factionOnly) {
                filter=FactionOnlyRegex.Replace(filter,"");
                filter=MultiSpaceRegex.Replace(filter," ").Trim();
            }
            MatchCollection grids=GridRegex.Matches(filter);
            string sector=null;
            if(grids.Count==1) { sector=grids[0].Value.Replace(" ","").ToUpperInvariant(); filter=filter.Remove(grids[0].Index,grids[0].Length).Trim(); }
            filter=FillerWordsRegex.Replace(filter,""); filter=MultiSpaceRegex.Replace(filter," ").Trim();
            string[] queryTokens=filter.Split(' ');
            List<Match> matches=new List<Match>(); int index=0;
            foreach(MapZone zone in places??new List<MapZone>()) {
                if(zone==null || string.IsNullOrWhiteSpace(zone.Name) || zone.Points==null || zone.Points.Length==0)continue;
                if(factionOnly && !zone.IsFaction) continue;
                if(sector!=null && Sector(zone.Centroid)!=sector)continue;
                int score=Rank(Normalize(zone.Name),filter,queryTokens);
                string locName=zone.DisplayName;
                if(!string.IsNullOrEmpty(locName) && locName!=zone.Name) {
                    int locScore=Rank(Normalize(locName),filter,queryTokens);
                    if(locScore>=0 && (score<0 || locScore<score)) score=locScore;
                }
                if(score>=0) matches.Add(new Match { Zone=zone,Score=score,Index=index,Distance=origin.HasValue?Metres(zone.Centroid,origin.Value):0 });
                index++;
            }
            matches.Sort((a,b)=> { int c=nearest?a.Distance.CompareTo(b.Distance):a.Score.CompareTo(b.Score); if(c==0)c=nearest?a.Score.CompareTo(b.Score):a.Distance.CompareTo(b.Distance); if(c==0)c=string.Compare(a.Zone.Name,b.Zone.Name,StringComparison.OrdinalIgnoreCase); return c==0?a.Index.CompareTo(b.Index):c; });
            foreach(Match match in matches)result.Add(match.Zone);
            return result;
        }
        public static List<MapZone> FindScumMap(ScumMapStore scumMap, string query, PointF? origin, int maxResults = 30) {
            List<MapZone> result = new List<MapZone>();
            // Explicit location searches use the full catalogue. Map visibility
            // controls drawing and click naming, not which destinations exist.
            if (scumMap == null) return result;
            string filter = Normalize(query ?? "");
            if (filter.Length > 120) return result;
            bool nearest = (NearestRegex.IsMatch(filter) || filter.Length == 0) && origin.HasValue;
            MatchCollection grids = GridRegex.Matches(filter);
            string sector = null;
            if (grids.Count == 1) {
                sector = grids[0].Value.Replace(" ", "").ToUpperInvariant();
                filter = filter.Remove(grids[0].Index, grids[0].Length).Trim();
            }
            filter = FillerWordsRegex.Replace(filter, "");
            filter = MultiSpaceRegex.Replace(filter, " ").Trim();
            string[] queryTokens = filter.Split(' ');

            Dictionary<string, int> catScoreCache = filter.Length > 0 ? new Dictionary<string, int>(StringComparer.Ordinal) : null;
            Dictionary<string, string> translatedNameCache = filter.Length > 0 ? new Dictionary<string, string>(StringComparer.Ordinal) : null;

            List<Match> matches = new List<Match>();
            int index = 0;
            foreach (ScumMapMarker m in scumMap.Markers) {
                PointF pt = m.Point;
                if (sector != null && Sector(pt) != sector) continue;
                string name = scumMap.GetMarkerDisplayName(m);
                ScumMapCategory cat;
                scumMap.CategoryById.TryGetValue(m.CategoryId, out cat);
                string catName = cat != null ? (cat.Name ?? "") : "";
                string secName = cat != null ? (cat.Section ?? "") : "";

                int score = -1;
                if (filter.Length == 0) {
                    score = 0;
                } else {
                    score = Rank(Normalize(name), filter, queryTokens);
                    string locObj;
                    if (!translatedNameCache.TryGetValue(name, out locObj)) {
                        locObj = Localization.GetMapObjectName(name);
                        translatedNameCache[name] = locObj;
                    }
                    if (!string.Equals(locObj, name, StringComparison.Ordinal)) {
                        int translatedScore = Rank(Normalize(locObj), filter, queryTokens);
                        if (translatedScore >= 0 && (score < 0 || translatedScore < score)) score = translatedScore;
                    }
                    if (!string.IsNullOrEmpty(m.Title) && !string.Equals(m.Title, name, StringComparison.OrdinalIgnoreCase)) {
                        int tScore = Rank(Normalize(m.Title), filter, queryTokens);
                        if (tScore >= 0 && (score < 0 || tScore < score)) score = tScore;
                    }
                    if (!string.IsNullOrEmpty(catName)) {
                        int catBest;
                        if (!catScoreCache.TryGetValue("C:" + catName, out catBest)) {
                            catBest = Rank(Normalize(catName), filter, queryTokens);
                            string locCat = Localization.GetCategoryName(catName);
                            if (!string.IsNullOrEmpty(locCat) && locCat != catName) {
                                int locScore = Rank(Normalize(locCat), filter, queryTokens);
                                if (locScore >= 0 && (catBest < 0 || locScore < catBest)) catBest = locScore;
                            }
                            catScoreCache["C:" + catName] = catBest;
                        }
                        if (catBest >= 0 && (score < 0 || catBest < score)) score = catBest;
                    }
                    if (!string.IsNullOrEmpty(secName)) {
                        int sScore;
                        if (!catScoreCache.TryGetValue("S:" + secName, out sScore)) {
                            sScore = Rank(Normalize(secName), filter, queryTokens);
                            catScoreCache["S:" + secName] = sScore;
                        }
                        if (sScore >= 0 && (score < 0 || sScore < score)) score = sScore;
                    }
                }
                if (score >= 0) {
                    MapZone mz = new MapZone {
                        Name = name,
                        IsMapObject = true,
                        Subtitle = !string.IsNullOrEmpty(catName) ? catName : secName,
                        Points = new PointF[] { pt },
                        Category = ZoneCategory.Custom
                    };
                    matches.Add(new Match {
                        Zone = mz,
                        Score = score,
                        Index = index,
                        Distance = origin.HasValue ? Metres(pt, origin.Value) : 0
                    });
                }
                index++;
            }

            matches.Sort((a, b) => {
                int c = nearest ? a.Distance.CompareTo(b.Distance) : a.Score.CompareTo(b.Score);
                if (c == 0) c = nearest ? a.Score.CompareTo(b.Score) : a.Distance.CompareTo(b.Distance);
                if (c == 0) c = string.Compare(a.Zone.Name, b.Zone.Name, StringComparison.OrdinalIgnoreCase);
                return c == 0 ? a.Index.CompareTo(b.Index) : c;
            });

            for (int i = 0; i < matches.Count && i < maxResults; i++) {
                result.Add(matches[i].Zone);
            }
            return result;
        }
        public static void SelfTest() {
            MapZone air=new MapZone { Name="Military Airfield",Points=new[]{new PointF(.1f,.1f)} };
            MapZone town=new MapZone { Name="Šibenik",Points=new[]{new PointF(.3f,.3f)} };
            MapZone fw=new MapZone { Name="D4 Clock house",Argb=-1,Points=new[]{new PointF(.1f,.02f)} };
            MapZone outpost=new MapZone { Name="Z3 Outpost",Points=new[]{new PointF(.2f,.8f)} };
            List<MapZone> places=new List<MapZone>{air,town,fw,outpost};
            if(Find(places,"\uD800airport\uDC00",null).Count!=1 || Find(places,"\uD800airport\uDC00",null)[0]!=air)
                throw new Exception("Malformed Unicode search failed.");
            if(Normalize("\uD800Šibenik\U0001F4CD\uDC00")!="sibenik")throw new Exception("Unicode normalization recovery failed.");
            foreach(string invalid in new[]{"\uFDD0","\uFFFE","\uFFFF","\U0010FFFF"})
                if(Normalize(invalid+"Šibenik")!="sibenik")throw new Exception("Unicode noncharacter search failed.");
            foreach(string q in new[]{"airfield military","airport","airfeild","mil air","military D4"}) if(Find(places,q,null).Count!=1 || Find(places,q,null)[0]!=air)throw new Exception("Search regression: "+q);
            if(Find(places,"sibenik",null)[0]!=town || Find(places,"airfield C3",null).Count!=0 || Find(places,"zzzzzz",null).Count!=0)throw new Exception("Search filters failed.");
            if(Find(places,"",new PointF(.3f,.3f))[0]!=town)throw new Exception("Nearby ranking failed.");
            if(Find(places,"faction",null).Count!=1 || Find(places,"faction",null)[0]!=fw)throw new Exception("Faction search failed.");
            if(Find(places,"faction D4",null).Count!=1 || Find(places,"faction D3",null).Count!=0)throw new Exception("Faction sector search failed.");
            if(Find(places,"aeropuerto",null).Count!=1 || Find(places,"aeropuerto",null)[0]!=air)throw new Exception("Spanish alias failed.");
            if(Find(places,"facción D4",null).Count!=1 || Find(places,"faccion",null).Count!=1)throw new Exception("Spanish faction search failed.");
            if(Find(places,"cuadricula D4",null).Count!=2)throw new Exception("Spanish grid search failed.");
            if(Find(places,"trader",null).Count!=1 || Find(places,"trader",null)[0]!=outpost)throw new Exception("Trader search failed.");
            if(Find(places,"traider",null).Count!=1 || Find(places,"comerciante",null).Count!=1)throw new Exception("Trader fuzzy search failed.");
        }
    }
}
