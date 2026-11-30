using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class StationShell : MonoBehaviour
    {
        public Texture2D menuArt, aegisStation, ghostStation, aegisWallpaper, ghostWallpaper, aegisEmblem, ghostEmblem;
        public enum ScreenId { Menu, Introduction, Access, Factions, Desktop, Operation, AccountAccess }
        public ScreenId Screen { get; private set; }
        public bool Ghost { get; private set; }
        public string Alias { get; private set; } = "";
        public int Wins { get; private set; }
        VisualElement root, surface, backdrop, overlay, layers;
        Label osClock, osConnection;
        AudioSource music, cues;
        LanRoom room;
        IOperationScreen operation;
        bool expert, reduced, introDesk, trainingShortcut;
        float introStart, pageStart, volume, effects;
        int sessionNumber;
        readonly List<string> activity = new List<string>();
        readonly Dictionary<string,AudioClip> clips = new Dictionary<string,AudioClip>();
        readonly Dictionary<string,Sprite> icons = new Dictionary<string,Sprite>();
        readonly Dictionary<string,VisualElement> windows = new Dictionary<string,VisualElement>();
        string[] appNames => Ghost ? GhostApps : AegisApps;
        static readonly string[] AegisApps = {"Trabajo","Terminal","Centro de seguridad","Explorador de archivos","Informes","Perfil","Configuración"};
        static readonly string[] GhostApps = {"Trabajo","Consola","Herramientas","Archivos","Registro de operaciones","Identidad","Configuración"};
        static readonly string[] AppIcons = {"folder","terminal","shield-check","folder-open","file-text","user-round","settings"};
        string Faction => Ghost ? "GHOST" : "AEGIS";
        string OperatorId => account == null ? "VIS-" + sessionNumber.ToString("X4") :
            "PC-" + account.Profile.operator_id.Substring(0, 8).ToUpperInvariant();
        Color Accent => Ghost ? new Color32(255,115,137,255) : new Color32(105,222,210,255);

        void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>("Station"));
            root.AddToClassList("station");
            var font = Resources.Load<Font>("Media/Fonts/InterUI");
            if (font) root.style.unityFontDefinition = FontDefinition.FromFont(font);
            volume = PlayerPrefs.GetFloat("pc.music", .32f);
            effects = PlayerPrefs.GetFloat("pc.sfx", .65f);
            reduced = PlayerPrefs.GetInt("pc.reduce", 0) == 1;
            music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.volume = volume * .5f;
            cues = gameObject.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("Media/Audio/ambient");
            if (music.clip) music.Play();
            room = gameObject.AddComponent<LanRoom>();
            room.Changed += RoomChanged;
            room.Started += StartNetworkOperation;
            ShowMenu();
        }

        void OnDestroy()
        {
            CancelIdentityFlow();
            ClearFacePhoto();
            operation?.Dispose();
            if (room) { room.Changed -= RoomChanged; room.Started -= StartNetworkOperation; }
        }

        void Update()
        {
            if (pendingAccount?.IsActive == false)
            {
                Access();
                root.Q<Label>("access-status").text = "La sesión expiró. Inicia sesión para continuar.";
            }
            if (account?.IsActive == false && (faceModal != null || facePhoto || photoFlow != null))
            {
                CloseFaceModal();
                ClearFacePhoto();
            }
            float age = Time.unscaledTime - pageStart;
            if (Screen == ScreenId.Menu && backdrop != null)
            {
                float wave = reduced ? 1 : 1.022f + Mathf.Sin(age * .12f) * .009f;
                backdrop.style.scale = new Scale(new Vector3(wave,wave,1));
            }
            if (Screen == ScreenId.Introduction)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - introStart) / (reduced ? .4f : 2.25f));
                backdrop.style.scale = new Scale(Vector3.one * (1 + (reduced ? 0 : t * .18f)));
                var meter = root.Q("boot-progress");
                if (meter != null) meter.style.width = Length.Percent(t * 100);
                if (t >= 1) FinishIntro();
            }
            if (Screen == ScreenId.Desktop && osClock != null)
            {
                string now = DateTime.Now.ToString("HH:mm");
                if (osClock.text != now) osClock.text = now;
                if (credential != null && credential.Authentication.text != IdentityCaption)
                {
                    RefreshCredential();
                    osConnection.text = DesktopConnection;
                }
            }
            operation?.Tick();
        }

        void Base(ScreenId screen, Texture2D image)
        {
            CloseFaceModal();
            operation?.Dispose(); operation = null;
            root.Clear(); windows.Clear(); overlay = null; layers = null; osClock = null; osConnection = null;
            credential = null; expandedCredential = null;
            pageStart = Time.unscaledTime; Screen = screen;
            surface = Box(root,"surface"); surface.EnableInClassList("ghost", Ghost);
            backdrop = Box(surface,"backdrop");
            if (image) backdrop.style.backgroundImage = new StyleBackground(image);
            backdrop.pickingMode = PickingMode.Ignore;
            if (!reduced && screen != ScreenId.Operation)
            {
                surface.style.opacity = .05f;
                var entering = surface;
                entering.schedule.Execute(() => entering.style.opacity = 1).StartingIn(35);
            }
        }

        internal static VisualElement Box(VisualElement parent, string css = "")
        {
            var v = new VisualElement(); if (!string.IsNullOrEmpty(css)) v.AddToClassList(css); parent.Add(v); return v;
        }
        internal static Label Text(VisualElement parent, string value, string css = "")
        {
            var v = new Label(value); if (!string.IsNullOrEmpty(css)) v.AddToClassList(css); parent.Add(v); return v;
        }
        VisualElement Icon(VisualElement p,string name, float size = 24)
        {
            var e = Box(p,"glyph"); e.style.width = size; e.style.height = size;
            if (!icons.TryGetValue(name, out var sprite)) { sprite = Resources.Load<Sprite>("Media/Icons/"+name); icons[name] = sprite; }
            if (sprite) e.style.backgroundImage = new StyleBackground(sprite);
            e.pickingMode = PickingMode.Ignore; return e;
        }
        VisualElement Picture(VisualElement p, Texture2D image, string css)
        {
            var e = Box(p,css); if (image) e.style.backgroundImage = new StyleBackground(image); return e;
        }
        Button ActionButton(VisualElement parent, string id, string title, string glyph, Action fn, string css = "")
        {
            var b = new Button(() => { Sound("click"); fn(); }) {name = id};
            b.AddToClassList("action"); if (css.Length>0) b.AddToClassList(css);
            if (glyph.Length>0) Icon(b,glyph);
            if (title.Length>0) Text(b,title,"button-text");
            parent.Add(b); b.RegisterCallback<PointerEnterEvent>(_=>Sound("hover")); return b;
        }
        void Sound(string id)
        {
            if (!cues || effects <= .001f) return;
            if (!clips.TryGetValue(id,out var clip)) { clip = Resources.Load<AudioClip>("Media/Audio/"+(id=="hover"?"key":id)); clips[id] = clip; }
            if (clip) cues.PlayOneShot(clip, effects * (id=="hover" || id=="key" ? .22f : .65f));
        }
        void Record(string message)
        {
            activity.Insert(0, DateTime.Now.ToString("HH:mm") + "   " + message);
            if (activity.Count > 30) activity.RemoveAt(activity.Count-1);
        }
        void CloseModal() { overlay?.RemoveFromHierarchy(); overlay=null; }
        VisualElement Modal(string title)
        {
            CloseModal(); overlay=Box(surface,"modal-shade");
            var card=Box(overlay,"modal-card"); var bar=Box(card,"row-between"); Text(bar,title,"h2");
            ActionButton(bar,"close-modal","","x",CloseModal,"icon-button").tooltip="Cerrar";
            return card;
        }

        public void ShowMenu()
        {
            CancelIdentityFlow();
            pendingAccount = null;
            if (room && room.Active) room.Cancel();
            Base(ScreenId.Menu,menuArt);
            var nav = Box(surface,"menu-content");
            Text(nav,"PROTOCOLO CERO","wordmark");
            Text(nav,"CYBER\nDUEL","menu-title");
            var opts=Box(nav,"menu-options");
            ActionButton(opts,"start","Iniciar operación","arrow-right",()=>{trainingShortcut=false; BeginIntro(false);},"primary");
            ActionButton(opts,"train","Entrenamiento","crosshair",()=>{trainingShortcut=true; BeginIntro(false);});
            ActionButton(opts,"settings","Configuración","settings",()=>Settings(Modal("Configuración")));
            ActionButton(opts,"credits","Créditos","file-text",Credits);
            ActionButton(opts,"exit","Salir","power",ConfirmExit);
            Text(surface,"Ingeniería de Software  ·  ESPE","institution");
            if (!reduced)
            {
                nav.style.translate=new Translate(-28,0);
                nav.schedule.Execute(()=>nav.style.translate=new Translate(0,0)).StartingIn(45);
            }
        }
        void ConfirmExit()
        {
            var c=Modal("Salir de la sesión");
            Text(c,"Se cerrará la partida local.","paragraph");
            ActionButton(c,"confirm-exit","Salir del juego","power",()=>{
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            },"primary");
        }
        void Credits()
        {
            var c=Modal("Créditos");
            Text(c,"PROTOCOLO CERO  /  CYBER DUEL","eyebrow");
            Text(c,"Proyecto universitario de Ingeniería de Software · ESPE","paragraph");
            Text(c,"Arte original del proyecto. Iconografía de Lucide. Inter de Rasmus Andersson e IBM Plex Mono de IBM.","paragraph");
            Text(c,"Sonido y música","subhead");
            string credit=Resources.Load<TextAsset>("Media/AudioCredits")?.text;
            Text(c,credit ?? "Las fuentes y licencias figuran en Docs/ASSET_CREDITS.md.","paragraph");
        }
        void Settings(VisualElement p)
        {
            SliderSetting(p,"Música ambiental",volume,v=>{volume=v; music.volume=v*.5f; PlayerPrefs.SetFloat("pc.music",v);});
            SliderSetting(p,"Efectos de sonido",effects,v=>{effects=v; PlayerPrefs.SetFloat("pc.sfx",v);});
            var t=new Toggle("Reducir movimiento e interferencias"){value=reduced,name="reduce-effects"};
            t.AddToClassList("toggle"); p.Add(t);
            t.RegisterValueChangedCallback(e=>{reduced=e.newValue; PlayerPrefs.SetInt("pc.reduce",reduced?1:0);});
        }
        void SliderSetting(VisualElement p,string label,float initial,Action<float> change)
        {
            var bar=Box(p,"setting-row"); var r=Box(bar,"row-between"); Text(r,label,"subhead");
            var number=Text(r,Mathf.RoundToInt(initial*100)+" %","small");
            var slider=new Slider(0,1){value=initial}; bar.Add(slider);
            slider.RegisterValueChangedCallback(e=>{change(e.newValue); number.text=Mathf.RoundToInt(e.newValue*100)+" %";});
        }
        void BeginIntro(bool toDesk)
        {
            introDesk=toDesk; Base(ScreenId.Introduction,Ghost?ghostStation:aegisStation); introStart=Time.unscaledTime;
            var panel=Box(surface,"boot-card"); Text(panel,Faction+" OS","eyebrow");
            Text(panel,toDesk?"Iniciando escritorio":"Encendiendo estación","h2");
            var track=Box(panel,"track"); Box(track,"track-fill").name="boot-progress";
            ActionButton(panel,"skip","Omitir introducción","arrow-right",FinishIntro,"quiet"); Sound("boot");
        }
        void FinishIntro()
        {
            if (Screen != ScreenId.Introduction) return;
            if (introDesk) { ShowDesktop(); if (trainingShortcut) OpenApp(0); } else Access();
        }
        void Access()
        {
            CancelIdentityFlow();
            pendingAccount = null;
            if (account != null)
            {
                account = null;
                Alias = "";
                ClearFacePhoto();
            }
            Base(ScreenId.Access,menuArt);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("access-scroll");
            surface.Add(scroll);
            var body=Box(scroll,"access-card"); body.AddToClassList("access-options");
            Text(body,"PROTOCOLO CERO   /   ACCESO","eyebrow"); Text(body,"Acceso a la estación","h1");
            Text(body,"Accede con una cuenta de Cyber Duel o juega como visitante sin conexión.","paragraph");
            var warning=Text(body,"","form-warning");
            warning.name="access-status";
            BuildIdentityActions(body, warning);
            Text(body,"Alias de visitante","subhead");
            var field=new TextField {name="guest-alias",value=Alias,maxLength=20}; field.AddToClassList("entry"); body.Add(field);
            Action go=()=>{
                string name=field.value.Trim();
                if (!ValidAlias(name))
                { warning.text="Usa de 2 a 20 letras, números, espacios, guiones o guiones bajos."; field.Focus(); return; }
                CancelIdentityFlow();
                account = null;
                ClearFacePhoto();
                if (Alias!=name || sessionNumber==0) { Wins=0; sessionNumber=UnityEngine.Random.Range(4096,65536); activity.Clear(); }
                Alias=name; PickFaction();
            };
            ActionButton(body,"guest","Continuar como visitante","arrow-right",go,"primary");
            field.RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Return){go();e.StopPropagation();}});
            ActionButton(body,"back-menu","Volver al menú","chevron-left",ShowMenu,"quiet"); field.Focus();
        }
        void PickFaction()
        {
            if (pendingAccount != null) return;
            Base(ScreenId.Factions,menuArt);
            var stage=Box(surface,"selection"); Text(stage,"PROTOCOLO CERO   /   OPERACIONES","eyebrow");
            Text(stage,"Elige tu facción","h1"); var cards=Box(stage,"faction-cards");
            FactionCard(cards,false); FactionCard(cards,true);
            ActionButton(stage,"back-access","Volver al acceso","chevron-left",Access,"quiet");
        }
        void FactionCard(VisualElement p,bool black)
        {
            var c=Box(p,"faction-card"); c.EnableInClassList("rival",black);
            Picture(c,black?ghostStation:aegisStation,"station-picture");
            var content=Box(c,"faction-body");
            Picture(content,black?ghostEmblem:aegisEmblem,"faction-emblem");
            Text(content,black?"BLACK HAT":"WHITE HAT","eyebrow"); Text(content,black?"GHOST":"AEGIS","faction-title");
            Text(content,black?"Sabotaje virtual e interferencia. Examina archivos y construye el paquete que pondrá a prueba la defensa.":"Protección y recuperación. Activa las defensas a tiempo y conserva la integridad del sistema.","paragraph");
            ActionButton(content,black?"pick-ghost":"pick-aegis",black?"Entrar en GHOST":"Entrar en AEGIS","arrow-right",()=>{
                Ghost=black;
                Record((account == null ? "Acceso de visitante a " : "Acceso de cuenta a ") + Faction+" OS");
                RememberFaction(Faction);
                BeginIntro(true);
            },"primary");
        }
    }
}
