using UnityEngine;
using Chameleon.UI;

namespace Chameleon.Minigames.SpaceWar
{
    // This scene has no network objects or references to Camp.
    public sealed class SpaceWarView : MonoBehaviour
    {
        [SerializeField] private FlightFeed _feed;
        private Texture2D _ship, _boss, _rock;
        private GUIStyle _font;
        private static readonly Color Void = new Color(.028f,.038f,.105f);
        private static readonly Color Grid = new Color(.075f,.105f,.205f);
        private static readonly Color Mint = BreathStyle.Lime;
        private static readonly Color Solar = BreathStyle.Sun;
        private static readonly Color Red = new Color(1,.26f,.4f);
        private static readonly Color[] Stars = { Mint, Solar, new Color(.82f,.62f,1), Red, Color.white };

        private void Awake()
        {
            _ship = Pixel(new[] { ".....W.....", "....WWW....", "....WGW....", "....GCG....",
                ".W.WGCGW.W.", ".WGWGGGWGW.", "WWGGWWWGGWW", "WCGGCWCGGCW",
                "CCW.CCC.WCC", "....SSS....", ".....R....." });
            _boss = Pixel(new[] { "..R...................R..", "...S.................S...", "...SS.....RRRRR.....SS...",
                "....SG..RRWWWWWRR..GS....", "R..GGGGRRRWWWWWRRRGGGG..R", "RR.GGGSSSCGGGGGCSSSGGG.RR",
                ".RRRSSGCCCGGGGGCCCGSSRRR.", ".RRGGGCCSSSWWWSSSCCGGGRR.", "..RCGCCSRRWWWWWRRSCCGCR..",
                "..RCGCSSRRWWWWWRRSSCGCR..", "..R.CCCRSSSWWWSSSRCCC.R..", "..S..GGCSSSSSSSSSCGG..S..",
                ".RS..GRGGCCCCCCCGGRG..SR.", ".R...RR.RGGCCCGGR.RR...R.", ".....S...SS...SS...S....." });
            _rock = Pixel(new[] { "...GGGG..", "..GWWWWG.", ".GWGGWWGG", "GWGCCGWWG", "GGGCCGWGG",
                "CGGGGGGCG", ".CGGCCCG.", ".CCGGGC..", "...CCC..." });
        }

        private static Texture2D Pixel(string[] rows)
        {
            int w = rows[0].Length;
            var t = new Texture2D(w, rows.Length, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < w; x++)
            {
                char c = x < rows[y].Length ? rows[y][x] : '.';
                t.SetPixel(x, rows.Length-1-y, c == 'W' ? Color.white : c == 'G' ? new Color(.41f,.59f,.83f) :
                    c == 'C' ? new Color(.19f,.17f,.38f) : c == 'S' ? Solar : c == 'R' ? Red : Color.clear);
            }
            t.Apply();
            return t;
        }

        private void OnDestroy() { Destroy(_ship); Destroy(_boss); Destroy(_rock); }
        private static void Draw(float x, float y, float w, float h, Color c, Texture t = null)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), t ? t : Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void Text(float x, float y, float w, string value, Color c, int size = 16)
        {
            _font.normal.textColor = c;
            _font.fontSize = size;
            GUI.Label(new Rect(x, y, w, 38), value, _font);
        }

        private void OnGUI()
        {
            if (!_feed || !_feed.Visible || _feed.Frame.Kind != GameKind.Space || Event.current.type != EventType.Repaint) return;
            if (_font == null) _font = new GUIStyle(GUI.skin.label)
                { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var f = _feed.Frame;
            var c = _feed.Config;
            int local = _feed.Seat;
            float scale = Mathf.Min(Screen.width/1112f, Screen.height/790f);
            if (scale <= 0 || !c || local < 0) return;
            int depth = GUI.depth;
            var matrix = GUI.matrix;
            GUI.depth = -100;
            Draw(0,0,Screen.width,Screen.height,Void);
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2-540*scale, Screen.height/2-380*scale,0),
                Quaternion.identity, new Vector3(scale,scale,1));
            BreathStyle.Panel(new Rect(0,0,690,42),Mint,14);
            Text(0,2,690,"КОСМИЧЕСКАЯ ВОЙНА     /     ПЕРЕХВАТЧИК",BreathStyle.Cream,21);
            Draw(0,49,690,5,Grid);
            Draw(0,49,690*Mathf.Clamp01(f.Health/Mathf.Max(1,f.MaxHealth)),5,Red);
            GUI.BeginGroup(new Rect(0,68,690,690));
            Draw(0,0,690,690,new Color(.038f,.058f,.145f));
            for (int i=0; i<10; i++)
            {
                Draw(i*69,0,1,690,Grid);
                Draw(0,(i*69+f.Time*24)%690,690,1,Grid);
            }
            for (int i=1; i<=115; ++i)
            {
                float y=(i*i*39+f.Time*(20+i%4*32))%690;
                Draw((i*97+i*i*13)%690,y,1+i%3,2+i%4,Stars[i%5]*.76f);
            }
            float bossX=f.BossX(c)*690, beam=f.BeamX(c)*690, width=c.BeamRadius*690;
            if (f.Firing(c))
            {
                Draw(beam-width,0,width*2,690,Red);
                Draw(beam-width*.55f,0,width*1.1f,690,Solar);
                Draw(beam-5,0,10,690,Color.white);
            }
            else if (f.Time%c.BeamPeriod<c.Warning)
            {
                Draw(beam-width,0,width*2,690,new Color(1,.1f,.2f,.15f));
                Draw(beam-width,0,2,690,Red); Draw(beam+width,0,2,690,Red);
                Text(beam-55,163,110,"ОПАСНО",Solar,13);
            }
            Draw(bossX-78,20,156,94,Color.white,_boss);
            for (int i=f.Earliest(c); i<=f.Latest(c); i++)
            {
                float x=f.MeteorX(i)*690, y=f.MeteorY(i,c)*690;
                float r=c.MeteorRadius*690*.77f;
                Draw(x-r,y-r,2*r,2*r,new Color(.92f,.65f,.73f),_rock);
            }
            for (int i=0; i<GameFrame.Slots; ++i)
            {
                if (!f.Joined(i)) continue;
                var p=f.At(i);
                if (p.Health<=0) continue;
                float x=p.X*690,y=p.Y*690;
                Color ink=i==local ? Mint : new Color(.8f,.69f,1);
                if (p.Shot>c.FireInterval*.6f) Draw(x-2,80,4,y-80,ink);
                if (p.Shield<=0 || (int)(f.Time*12)%2==0) Draw(x-22,y-22,44,44,ink,_ship);
                Draw(x-19,y+26,38*p.Health/c.PilotHealth,3,ink);
                Text(x-40,y+25,80,i==local ? "ВЫ" : $"P{i+1}",ink,12);
            }
            if (f.Retry>0 || f.At(local).Health<=0)
            {
                Draw(110,292,470,80,Void);
                Text(110,313,470,f.Retry>0 ? $"Новый вылет через {f.Retry:0.0} с" : "Ждите еду или победу команды",Solar,21);
            }
            GUI.EndGroup();
            Text(714,0,366,_feed.Score,Solar,17);
            BreathStyle.Panel(new Rect(716,68,364,690),Solar,24);
            BreathStyle.Fill(new Rect(732,198,332,218),BreathStyle.Pine,15);
            BreathStyle.Fill(new Rect(732,434,332,153),BreathStyle.Shade,15);
            BreathStyle.Badge(742,97,false,42);
            Text(716,96,364,$"Вылет {f.Attempt}",Mint,26);
            Text(716,142,364,$"Босс    {Mathf.CeilToInt(f.Health)} / {f.MaxHealth:0}",Color.white,19);
            for(int i=0; i<GameFrame.Slots; ++i)
            {
                int y=204+i*42;
                Text(731,y,108,i==local ? "ВЫ" : $"Пилот {i+1}",f.Joined(i)?Color.white:Color.gray,14);
                Draw(852,y+15,184,9,Void);
                if (f.Joined(i)) Draw(852,y+15,184*f.At(i).Health/c.PilotHealth,9,i==local ? Mint : Solar);
            }
            Text(716,440,364,"WASD    /    Манёвр",Color.white);
            Text(716,474,364,"Пробел    /    Огонь вверх",Color.white);
            Text(716,508,364,"R    /    Стучать в клетку",Color.white);
            Text(716,542,364,"Tab    /    Посмотреть лагерь",Color.white);
            Text(716,620,364,"Уклоняйтесь от луча и камней.",Solar,15);
            Text(716,654,364,"Еда пополняет здоровье всей группы.",Mint,14);
            Text(716,688,364,"Победа открывает клетку.",Mint,15);
            GUI.matrix = matrix;
            GUI.depth = depth;
        }
    }
}
