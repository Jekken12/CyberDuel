using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed partial class StationShell
    {
        VisualElement roomContents;
        TextField address, portField;
        string lastIp="127.0.0.1", lastPort="7777";
        bool inNetworkOperation;
        OperationKind selectedOperation;
        bool unread;
        CredentialView credential, expandedCredential;

        sealed class CredentialView
        {
            public Label Alias, Authentication, Otp, Face;
            public VisualElement Avatar;
            public Image Photo;
        }
        string[] docs = {"Protocolo de acceso","Guía de operación","Política de invitados"};

        void ShowDesktop()
        {
            Base(ScreenId.Desktop,Ghost?ghostWallpaper:aegisWallpaper); inNetworkOperation=false; roomContents=null;
            var top=Box(surface,"os-top"); var brand=Box(top,"row");
            Picture(brand,Ghost?ghostEmblem:aegisEmblem,"mini-emblem"); Text(brand,Faction+" OS","os-brand");
            Text(brand,Ghost?"/  CONSOLA DE OPERACIONES":"/  ESTACIÓN DE SEGURIDAD","os-edition");
            var status=Box(top,"row"); Icon(status,"network",21);
            osConnection=Text(status,DesktopConnection,"status-text");
            ActionButton(status,"notifications","","bell",()=>OpenApp(7),"icon-button").tooltip="Notificaciones";
            osClock=Text(status,DateTime.Now.ToString("HH:mm"),"clock");
            ActionButton(status,"logout","","power",ConfirmIdentityLogout,"icon-button").tooltip="Cerrar sesión";

            var desktop=Box(surface,"desktop-body");
            Credential(desktop);
            var launch=Box(desktop,Ghost?"ghost-launch":"aegis-launch");
            Text(launch,Ghost?"GHOST  /  OPERACIONES":"ÁREA DE TRABAJO","eyebrow");
            Text(launch,Ghost?"Puesto de operaciones":"Estación de defensa","desktop-heading");
            ActionButton(launch,"desktop-work","Abrir Trabajo","folder-open",()=>OpenApp(0),"desk-launch");
            if (Ghost)
            {
                var recent=Box(desktop,"ghost-log");Text(recent,"REGISTRO LOCAL","eyebrow");
                Text(recent,activity.Count>0?activity[0]:"Estación disponible","small");
            }
            layers=Box(desktop,"window-layer"); layers.pickingMode=PickingMode.Ignore;
            layers.RegisterCallback<GeometryChangedEvent>(_=>{foreach(var w in windows.Values) ClampWindow(w,w.style.left.value.value,w.style.top.value.value);});
            var dock=Box(desktop,Ghost?"ghost-dock":"aegis-dock");
            for (int i=0;i<appNames.Length;i++)
            {
                int index=i; var b=ActionButton(dock,"app-"+i,"",i==2&&Ghost?"wrench":AppIcons[i],()=>OpenApp(index),"dock-button");
                b.tooltip=appNames[i]; b.Q(className:"glyph").style.width=31;b.Q(className:"glyph").style.height=31;
                if (!Ghost) Text(b, i==2?"Seguridad":i==3?"Archivos":appNames[i],"dock-label");
            }
        }

        void Credential(VisualElement parent)
        {
            var card = new Button(() => { Sound("open"); OpenCredential(); })
            { name = "expand-credential", tooltip = "Ampliar credencial del operador" };
            card.AddToClassList("credential");
            parent.Add(card);
            var header = Box(card, "row-between");
            Text(header, Ghost ? "IDENTIDAD CLANDESTINA" : "CREDENCIAL DE SEGURIDAD", "eyebrow");
            var marks = Box(header, "row");
            Picture(marks, Ghost ? ghostEmblem : aegisEmblem, "credential-emblem");
            Icon(marks, "maximize-2", 20);
            credential = DrawCredential(card, false);
            RefreshCredential();
        }

        void OpenCredential()
        {
            var card = Modal("Credencial del operador");
            card.name = "expanded-credential";
            card.AddToClassList("credential-detail-modal");
            expandedCredential = DrawCredential(card, true);
            card.RegisterCallback<DetachFromPanelEvent>(_ => expandedCredential = null);
            RefreshCredential();
        }

        CredentialView DrawCredential(VisualElement card, bool expanded)
        {
            var person = Box(card, "person");
            var portrait = Box(person, "avatar");
            var avatar = Icon(portrait, AccountAvatar, expanded ? 74 : 48);
            var photo = new Image { name = expanded ? "operator-photo-expanded" : "operator-photo",
                scaleMode = ScaleMode.ScaleAndCrop };
            photo.AddToClassList("credential-photo"); portrait.Add(photo);
            var data = Box(person, "person-data");
            var alias = Text(data, Alias, "person-name"); alias.enableRichText = false;
            Text(data, OperatorId, "id-number").name = expanded ? "expanded-operator-id" : "operator-id";
            if (expanded && account != null) Text(data, account.Profile.operator_id, "small");
            Text(data, Faction + "  /  " + (Ghost ? "Black Hat" : "White Hat"), "credential-role");
            Text(data, "Rango " + (account?.Profile.rank ?? (Wins >= 3 ? "Sénior" : "Inicial")), "small");
            Text(data, account == null ? $"{Wins} victorias en sesión" :
                $"{account.Profile.wins} victorias · {account.Profile.losses} derrotas", "small");
            if (expanded && account != null) Text(data, $"{Wins} victorias en esta sesión", "small");
            if (expanded) Picture(person, Ghost ? ghostEmblem : aegisEmblem, "card-emblem");
            var badges = Box(card, "credential-badges");
            var auth = Text(badges, "", "credential-badge"); auth.name = expanded ? "expanded-auth-status" : "operator-auth-status";
            var otp = Text(badges, "", "credential-badge"); otp.name = expanded ? "expanded-otp-status" : "operator-otp-status";
            var face = Text(badges, "", "credential-badge"); face.name = expanded ? "expanded-face-status" : "operator-face-status";
            return new CredentialView { Alias = alias, Authentication = auth, Otp = otp, Face = face, Avatar = avatar, Photo = photo };
        }

        private void RefreshCredential()
        {
            RefreshCredential(credential);
            RefreshCredential(expandedCredential);
        }

        void RefreshCredential(CredentialView view)
        {
            if (view == null) return;
            bool active = account?.IsActive == true;
            bool otp = active && account.Profile.otp_verified;
            string face = FaceCaption;
            view.Alias.text = Alias;
            view.Alias.tooltip = Alias;
            view.Authentication.text = IdentityCaption;
            view.Authentication.EnableInClassList("credential-confirmed", active);
            view.Otp.text = "TOTP comprobado";
            view.Otp.EnableInClassList("credential-confirmed", otp);
            view.Otp.style.display = otp ? DisplayStyle.Flex : DisplayStyle.None;
            view.Face.text = face;
            view.Face.EnableInClassList("credential-confirmed", active && account.Profile.face_status == "verified");
            view.Face.EnableInClassList("credential-enrolled", active && account.Profile.face_status == "enrolled");
            view.Face.style.display = face.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            view.Photo.image = active ? facePhoto : null;
            view.Photo.style.display = view.Photo.image ? DisplayStyle.Flex : DisplayStyle.None;
            view.Avatar.style.display = view.Photo.image ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void OpenApp(int index)
        {
            if (Screen!=ScreenId.Desktop) return;
            string key="window-"+index;
            if(windows.TryGetValue(key,out var existing))
            {
                existing.style.display=DisplayStyle.Flex;FocusWindow(existing);Sound("open");return;
            }
            string title=index==7?"Notificaciones":appNames[index];
            var win=Box(layers,"app-window");win.name=key;windows.Add(key,win);
            win.style.width=index==0?890:index==3?850:720;win.style.left=Ghost?205+windows.Count*25:190+windows.Count*26;
            win.style.top=92+((windows.Count-1)%4)*35;
            win.RegisterCallback<PointerDownEvent>(_=>FocusWindow(win),TrickleDown.TrickleDown);
            var bar=Box(win,"window-bar");var grip=Box(bar,"window-grip");Icon(grip,index==7?"bell":AppIcons[index],19);Text(grip,title,"window-title");
            var controls=Box(bar,"row");
            ActionButton(controls,key+"-min","","minus",()=>{win.style.display=DisplayStyle.None;Sound("close");},"window-control").tooltip="Minimizar";
            ActionButton(controls,key+"-close","","x",()=>{if(index==0)roomContents=null;win.RemoveFromHierarchy();windows.Remove(key);Sound("close");},"window-control").tooltip="Cerrar";
            MakeDraggable(grip,win);
            win.RegisterCallback<GeometryChangedEvent>(e=>{if(e.oldRect.size!=e.newRect.size)ClampWindow(win,win.style.left.value.value,win.style.top.value.value);});
            var scroll=new ScrollView(ScrollViewMode.Vertical);scroll.AddToClassList("window-scroll");win.Add(scroll);
            var content=Box(scroll,"window-content"); FocusWindow(win);Sound("open");
            switch(index)
            {
                case 0: roomContents=content; WorkFolder(); break;
                case 1: Terminal(content);break;
                case 2: Security(content);break;
                case 3: Files(content);break;
                case 4: History(content,false);break;
                case 5: ShowIdentityProfile(content);break;
                case 6: Settings(content);break;
                case 7: History(content,true);break;
            }
        }
        void FocusWindow(VisualElement window)
        {
            foreach(var w in windows.Values)w.EnableInClassList("focused",w==window);
            window.BringToFront();
        }
        void MakeDraggable(VisualElement grip,VisualElement win)
        {
            int pointer=-1;Vector2 origin=default,pos=default;
            grip.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0)return; pointer=e.pointerId;origin=e.position;pos=new Vector2(win.resolvedStyle.left,win.resolvedStyle.top);
                grip.CapturePointer(pointer);e.StopPropagation();
            });
            grip.RegisterCallback<PointerMoveEvent>(e=>{if(e.pointerId==pointer){Vector2 delta=(Vector2)e.position-origin;ClampWindow(win,pos.x+delta.x,pos.y+delta.y);}});
            grip.RegisterCallback<PointerUpEvent>(e=>{if(e.pointerId==pointer){grip.ReleasePointer(pointer);pointer=-1;}});
            grip.RegisterCallback<PointerCaptureOutEvent>(_=>pointer=-1);
        }
        void ClampWindow(VisualElement win,float x,float y)
        {
            if(layers==null || !float.IsFinite(layers.layout.width) || !float.IsFinite(win.layout.width))return;
            win.style.left=Mathf.Clamp(x,0,Mathf.Max(0,layers.layout.width-win.layout.width));
            win.style.top=Mathf.Clamp(y,0,Mathf.Max(0,layers.layout.height-win.layout.height));
        }
        void Terminal(VisualElement p)
        {
            Text(p,Ghost?"Consola local":"Terminal de estación","h2");
            var transcript=Text(p,"help   ·   whoami   ·   status   ·   clear","console-text");
            var cmd=new TextField{name="desk-command",maxLength=48};cmd.AddToClassList("entry");p.Add(cmd);
            cmd.RegisterCallback<KeyDownEvent>(e=>{
                if(e.keyCode!=KeyCode.Return&&e.keyCode!=KeyCode.KeypadEnter)return;
                string value=cmd.value.Trim().ToLowerInvariant();cmd.value="";
                var response=value=="help"?"help · whoami · status · clear":value=="whoami"?Alias+" / "+OperatorId:
                    value=="status"?room.Status:"Orden de estación desconocida. Escribe help.";
                if(value=="clear")transcript.text="";else{string lines=transcript.text+"\n› "+value+"\n"+response;transcript.text=lines.Length>650?lines.Substring(lines.Length-650):lines;}
                Sound("key");e.StopPropagation();
            });cmd.Focus();
        }
        void Security(VisualElement p)
        {
            Text(p,Ghost?"Herramientas de operación":"Centro de seguridad","h2");
            Text(p,Ghost?"Inventario de herramientas ficticias del operador.":"Estado de los servicios de la estación de demostración.","paragraph");
            foreach(var item in new[]{("network","Transporte",room.Connected?"LAN conectada":"Local"),("shield-check","Acceso","Visitante"),("terminal","Intérprete","Simulación interna")})
            {var row=Box(p,"list-row");Icon(row,item.Item1);Text(row,item.Item2,"grow");Text(row,item.Item3,"small");}
            ActionButton(p,"open-work-security","Abrir Trabajo","folder",()=>OpenApp(0));
        }
        void Files(VisualElement p)
        {
            p.Clear();Text(p,Ghost?"Archivos del operador":"Explorador de archivos","h2");
            Text(p,"Inicio  /  Documentos","eyebrow");
            foreach(string filename in docs)
            {
                ActionButton(p,"doc-"+Array.IndexOf(docs,filename),filename,"file-text",()=>{
                    p.Clear();Text(p,filename,"h2");Text(p,filename==docs[0]?"El acceso de visitante utiliza un alias temporal y un avatar genérico.":
                        filename==docs[1]?"Abre Trabajo y selecciona una dificultad. En Malware Delivery, AEGIS escribe defensas y GHOST prepara el paquete de envío.":
                        "La estación conserva el perfil en memoria durante la sesión. No solicita fotografías ni datos de acceso.","paragraph");
                    ActionButton(p,"back-files","Documentos","chevron-left",()=>Files(p));
                });
            }
        }
        void History(VisualElement p,bool notifications)
        {
            p.Clear();Text(p,notifications?"Centro de notificaciones":"Historial de actividad","h2");
            if(notifications && !unread) Text(p,"Estás al día.","paragraph");
            else foreach(string line in activity)Text(p,line,"activity-line");
            if(notifications && unread)ActionButton(p,"read-all","Marcar como leídas","check",()=>{unread=false;History(p,true);});
        }

        void RoomChanged()
        {
            if(!this)return;
            if(Screen==ScreenId.Operation && inNetworkOperation && !room.Playing)
            {
                Record(room.Status); unread=true; ShowDesktop(); OpenApp(0); return;
            }
            if(Screen!=ScreenId.Desktop)return;
            if(osConnection!=null)osConnection.text=DesktopConnection;
            if(roomContents!=null && roomContents.panel!=null)WorkFolder();
        }
        void WorkFolder()
        {
            var p=roomContents;if(p==null)return;p.Clear();
            Text(p,"OPERACIONES  /  "+Faction,"eyebrow");Text(p,"Trabajo","h2");
            var kind=room.Active && (room.IsHost || room.Connected)?room.SelectedOperation:selectedOperation;
            var selection=Box(p,"row");
            foreach(var choice in new[]{OperationKind.Delivery,OperationKind.Firewall,OperationKind.Data})
            {
                var option=OperationCatalog.Get(choice);
                ActionButton(selection,"select-"+option.Id,option.Title,
                    choice==OperationKind.Data?"fingerprint":choice==OperationKind.Firewall?"shield":"crosshair",
                    ()=>{selectedOperation=choice;WorkFolder();},kind==choice?"chip-on":"chip").SetEnabled(!room.Active);
            }
            var descriptor=OperationCatalog.Get(kind);
            var mode=Box(p,"mode-tile");Icon(mode,"crosshair",40);var copy=Box(mode,"grow");
            Text(copy,descriptor.Title,"subhead").name="work-operation";
            Text(copy,descriptor.Brief,"small");
            var options=Box(p,"row");
            ActionButton(options,"difficulty-easy","Principiante","",()=>{expert=false;WorkFolder();},expert?"chip":"chip-on").SetEnabled(!room.Active);
            ActionButton(options,"difficulty-hard","Experta","",()=>{expert=true;WorkFolder();},expert?"chip-on":"chip").SetEnabled(!room.Active);
            ActionButton(p,"launch-training","Iniciar entrenamiento","play",()=>LaunchOperation(false),"primary").SetEnabled(!room.Active);
            Text(p,"Sala de red local","subhead");
            Text(p,room.Status,"room-status").name="room-status";
            if(!room.Active)
            {
                var fields=Box(p,"row");address=new TextField("Dirección IPv4"){value=lastIp,name="join-ip"};address.AddToClassList("ip-field");fields.Add(address);
                address.RegisterValueChangedCallback(e=>lastIp=e.newValue.Trim());
                portField=new TextField("Puerto"){value=lastPort,maxLength=5,name="join-port"};portField.AddToClassList("port-field");fields.Add(portField);
                portField.RegisterValueChangedCallback(e=>lastPort=e.newValue);
                ActionButton(fields,"join","Conectar","network",()=>{if(ReadPort(out ushort port))room.Join(Ghost,Alias,lastIp,port);},"chip").SetEnabled(room.Available);
                ActionButton(p,"host","Crear partida","server",()=>{if(ReadPort(out ushort port))room.Host(Ghost,expert,Alias,port,selectedOperation);},"chip").SetEnabled(room.Available);
            }
            if(room.Active)
            {
                string other = Ghost ? "AEGIS" : "GHOST";
                Text(p,$"{room.LocalAlias} · {Faction} · {(room.LocalReady?"preparado":"en espera")}","small").enableRichText=false;
                Text(p,room.BothPresent
                    ? $"{room.PeerAlias} · {other} · {(room.PeerReady?"preparado":"en espera")}"
                    : $"Plaza reservada para {other}","small").enableRichText=false;
                if (room.Connected || room.IsHost)
                    Text(p,room.Expert?"Dificultad experta":"Dificultad principiante","small");
                ActionButton(p,"ready",room.LocalReady?"Preparado":"Estoy preparado","check",()=>room.SetReady(true),"chip")
                    .SetEnabled(room.BothPresent && !room.Playing && !room.LocalReady);
            }
            if(room.Active)ActionButton(p,"cancel-search","Cancelar / salir de la sala","x",()=>room.Cancel(),"quiet");
            Text(p,"Salas privadas por Internet · Photon Fusion pendiente","small");
            var catalog=new Foldout{text="Próximos desafíos",value=false};
            p.Add(catalog);
            foreach(var def in OperationCatalog.Rounds)
            {
                if(def.Module!=null)continue;
                var row=Box(catalog,"list-row");
                var img=Box(row,"glyph");img.style.width=38;img.style.height=38;img.style.marginRight=12;
                img.style.backgroundImage=new StyleBackground(Resources.Load<Sprite>(def.Sprite));
                var detail=Box(row,"grow");Text(detail,def.Title,"subhead");Text(detail,def.Brief+"  ·  En desarrollo","small");
            }
        }
        bool ReadPort(out ushort port)
        {
            if(ushort.TryParse(lastPort,out port)&&port>0)return true;
            var label=roomContents.Q<Label>("room-status");if(label!=null)label.text="El puerto debe estar entre 1 y 65535.";return false;
        }
        void StartNetworkOperation(){ if(Screen==ScreenId.Desktop)LaunchOperation(true); }
        void LaunchOperation(bool network)
        {
            var descriptor=OperationCatalog.Get(network?room.SelectedOperation:selectedOperation);
            var session=network?room.Operation:descriptor.Module.Train(Ghost,expert);
            if(session==null)return;
            Base(ScreenId.Operation,Ghost?ghostWallpaper:aegisWallpaper);
            inNetworkOperation=network;
            var panel=Box(surface,"operation-host");
            Action<bool> finish=won=>{
                if(won)Wins++;
                Record((network?"LAN":"Entrenamiento")+" · "+descriptor.Title+" · "+
                    (won?"Victoria de ":"Resultado favorable al rival de ")+Faction);
                unread=true;
                inNetworkOperation=false;
                if(network)room.Operation?.Dispose();
                trainingShortcut=false;ShowDesktop();if(network)OpenApp(0);
            };
            Action<string> cue=id=>Sound(id=="win"?"victory":id=="lose"?"defeat":id);
            operation=new BriefedOperationScreen(panel,descriptor,session,Ghost,reduced,
                !network,Ghost?ghostEmblem:aegisEmblem,finish,cue,()=>{
                    if(network)room.Cancel();
                    else { trainingShortcut=false;ShowDesktop();OpenApp(0); }
                });
        }
    }
}
