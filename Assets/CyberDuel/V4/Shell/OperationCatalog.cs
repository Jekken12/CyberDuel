using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public interface IOperationModule
    {
        string Id { get; }
        IOperationSession Train(bool ghost, bool expert);
        IOperationScreen Create(VisualElement host,bool ghost,bool expert,Action<bool> completed,
            Action<string> sound,bool reduced,IOperationSession session);
    }

    public sealed class DeliveryModule : IOperationModule
    {
        public string Id => "delivery";
        public IOperationSession Train(bool ghost, bool expert) => OperationView.CreateTraining(ghost, expert, briefing: true);
        public IOperationScreen Create(VisualElement host,bool ghost,bool expert,Action<bool> completed,
            Action<string> sound,bool reduced,IOperationSession session)
        {
            var view = session == null ? new OperationView(host,ghost,expert,completed,sound,reduced) :
                new OperationView(host,ghost,expert,completed,sound,reduced,session);
            var media = UnityEngine.Resources.Load<MediaCatalog>("V4Media");
            view.SetInterferenceSprite(media.Get("Interference_Overlay"));
            return view;
        }
    }

    public sealed class FirewallModule : IOperationModule
    {
        public string Id => "firewall";
        public IOperationSession Train(bool ghost, bool expert) => new FirewallTrainingSession(ghost, expert);
        public IOperationScreen Create(VisualElement host, bool ghost, bool expert, Action<bool> completed,
            Action<string> sound, bool reduced, IOperationSession session) =>
            new FirewallView(host, ghost, completed, sound, reduced, session);
    }

    public sealed class OperationDescriptor
    {
        public readonly string Id, Title, Brief, Sprite;
        public readonly IOperationModule Module;
        public readonly OperationBriefing Briefing;
        public OperationDescriptor(string id,string title,string brief,string sprite,IOperationModule module=null,
            OperationBriefing briefing=null)
        { Id=id;Title=title;Brief=brief;Sprite=sprite;Module=module;Briefing=briefing; }
    }

    public static class OperationCatalog
    {
        public static readonly IReadOnlyList<OperationDescriptor> Rounds = Array.AsReadOnly(new[]{
            new OperationDescriptor("delivery","Malware Delivery","Paquete virtual contra defensa de terminal.",
                "Media/Malware/03",new DeliveryModule(),new OperationBriefing(
                    new RoleBriefing("Activa las cuatro capas antes de que llegue el paquete.",
                        ("terminal", "Copia cada comando. Intro confirma y Retroceso corrige."),
                        ("triangle-alert", "Cada carácter incorrecto resta 5 puntos. Una orden inválida no activa su capa."),
                        ("shield-check", "Ganas al completar las cuatro capas a tiempo o si GHOST no envía un paquete válido.")),
                    new RoleBriefing("Prepara un paquete virtual correcto y completa la transferencia.",
                        ("folder-open", "Inspecciona el canal, el tamaño y el sello de los archivos."),
                        ("send", "Arrastra los archivos al paquete en el orden indicado y pulsa Enviar."),
                        ("clock", "Un paquete incorrecto se rechaza y el reloj sigue. Ganas si llega tras 5 segundos antes de que AEGIS complete la defensa.")))),
            new OperationDescriptor("firewall","Firewall Siege","Tráfico en tres rutas contra el cortafuegos del servidor.",
                "Media/Hardware/03",new FirewallModule(),new OperationBriefing(
                    new RoleBriefing("Mantén el servidor operativo hasta que termine el tiempo.",
                        ("activity", "Vigila las tres rutas y compara las señales con la política de seguridad."),
                        ("eye", "Arrastra a Inspeccionar para revelar el sello. El paquete sigue avanzando."),
                        ("shield-check", "Bloquea amenazas y permite tráfico legítimo. Un falso positivo reduce la integridad.")),
                    new RoleBriefing("Agota la integridad del servidor antes de que termine el tiempo.",
                        ("file-text", "Elige un paquete y una de las tres rutas."),
                        ("send", "Envía amenazas y mezcla señuelos con tráfico legítimo."),
                        ("activity", "Administra la energía y observa qué paquetes fueron bloqueados o recibidos.")))),
            new OperationDescriptor("crypto","Crypto Lockdown","Circuito de recuperación autorizada.","Media/Crypto/06"),
            new OperationDescriptor("data","Data Corruption","Reconstrucción y validación de bloques.","Media/Hardware/07"),
            new OperationDescriptor("blackout","System Blackout","Rutas y relaciones de confianza.","Media/Hardware/08")
        });

        public static OperationDescriptor Get(OperationKind kind) =>
            kind == OperationKind.Firewall ? Rounds[1] : Rounds[0];
    }

    // Contract for the eventual five-module match. A void round keeps its slot for replay.
    public sealed class MatchSeries
    {
        public int AegisStars { get; private set; }
        public int GhostStars { get; private set; }
        public int Completed => AegisStars+GhostStars;
        public bool Finished => Completed==OperationCatalog.Rounds.Count;
        public bool? GhostWinner => Finished ? GhostStars>AegisStars : (bool?)null;
        public bool Record(string moduleId,bool? ghostWon)
        {
            if(Finished || !ghostWon.HasValue || OperationCatalog.Rounds[Completed].Id!=moduleId)return false;
            if(ghostWon.Value)GhostStars++; else AegisStars++;
            return true;
        }
    }
}
