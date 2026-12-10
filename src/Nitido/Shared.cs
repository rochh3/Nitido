using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace Nitido
{
    public static class Json
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 };
        public static string Ser(object o) { return js.Serialize(o); }
        public static object Parse(string s) { return js.DeserializeObject(s); }
        public static List<object> List(object o)
        {
            if (o == null) return new List<object>();
            if (o is object[]) return ((object[])o).ToList();
            if (o is IList) return ((IList)o).Cast<object>().ToList();
            return new List<object>();
        }
        public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object> ?? new Dictionary<string, object>(); }
        public static string Str(Dictionary<string, object> d, string k, string def = null) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : def; }
        public static int Int(Dictionary<string, object> d, string k, int def) { object v; if (d.TryGetValue(k, out v) && v != null) try { return Convert.ToInt32(v); } catch { } return def; }
        public static bool Bool(Dictionary<string, object> d, string k, bool def) { object v; if (d.TryGetValue(k, out v) && v is bool) return (bool)v; return def; }
        public static List<string> Strs(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? List(v).Select(x => Convert.ToString(x)).ToList() : new List<string>(); }
    }

    // Definiciones de herramientas e instrucciones: las comparten la app y el servidor MCP
    public static class ToolDefs
    {
        static Dictionary<string, object> P(string type, string desc) { return new Dictionary<string, object> { { "type", type }, { "description", desc } }; }
        static Dictionary<string, object> Arr(string desc, string itemType = "string") { return new Dictionary<string, object> { { "type", "array" }, { "description", desc }, { "items", new Dictionary<string, object> { { "type", itemType } } } }; }

        static Dictionary<string, object> T(string name, string desc, Dictionary<string, object> props = null, params string[] required)
        {
            var schema = new Dictionary<string, object> { { "type", "object" }, { "properties", props ?? new Dictionary<string, object>() } };
            if (required.Length > 0) schema["required"] = required.ToList();
            return new Dictionary<string, object> { { "name", name }, { "description", desc }, { "input_schema", schema } };
        }

        static Dictionary<string, object> Props(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        public static List<object> Definitions()
        {
            var motivo = P("string", "Explicación breve para el usuario de por qué se hace");
            return new List<object> {
                T("resumen_sistema", "Datos generales: Windows, procesador, RAM, discos y espacio libre, gráfica, tiempo encendido."),
                T("listar_carpeta", "Lista el contenido de una carpeta (subcarpetas y archivos con tamaño y fecha).", Props("ruta", P("string", "Ruta absoluta")), "ruta"),
                T("tamanos_subcarpetas", "Calcula cuánto ocupa cada subcarpeta de una ruta, ordenado de mayor a menor. Útil para encontrar qué llena el disco. Puede tardar hasta 90 s en carpetas enormes.",
                    Props("ruta", P("string", "Ruta absoluta, p.ej. C:\\Users\\nombre"), "max_resultados", P("integer", "Por defecto 25")), "ruta"),
                T("buscar_archivos_grandes", "Busca los archivos más grandes dentro de una carpeta (recursivo).",
                    Props("ruta", P("string", "Ruta absoluta"), "tamano_min_mb", P("integer", "Tamaño mínimo en MB (por defecto 200)"), "max_resultados", P("integer", "Por defecto 30")), "ruta"),
                T("buscar_archivos", "Busca archivos por nombre con comodines (p.ej. *.exe, *instalador*) dentro de una carpeta, recursivo.",
                    Props("ruta", P("string", "Carpeta donde buscar"), "patron", P("string", "Patrón con comodines"), "max_resultados", P("integer", "Por defecto 100")), "ruta", "patron"),
                T("info_archivo", "Información detallada de un archivo: tamaño, fechas, editor/versión, firma digital (válida o no) y hash SHA-256. Úsalo para valorar si un ejecutable es de fiar.",
                    Props("ruta", P("string", "Ruta absoluta del archivo")), "ruta"),
                T("leer_archivo_texto", "Lee un archivo de texto (scripts, logs, configuraciones .bat .ps1 .txt .log .ini .json...).",
                    Props("ruta", P("string", "Ruta absoluta"), "max_caracteres", P("integer", "Por defecto 8000")), "ruta"),
                T("analizar_basura", "Mide cuánto ocupa cada categoría de archivos basura (temporales, cachés de navegadores y apps, papelera, Windows Update, informes de errores...). Devuelve los ids de categoría."),
                T("listar_aplicaciones", "Lista los programas instalados con versión, editor, fecha de instalación, tamaño e id (para desinstalar).",
                    Props("filtro", P("string", "Texto opcional para filtrar por nombre o editor"))),
                T("listar_arranque", "Lista los programas que se abren al iniciar Windows, con su estado (activado/desactivado), comando, editor e id."),
                T("listar_procesos", "Lista los procesos en ejecución: pid, nombre, RAM, ruta del ejecutable y editor. Ordenado por memoria."),
                T("listar_conexiones_red", "Conexiones de red TCP activas por proceso (dirección remota, estado). Útil para detectar programas que se comunican con sitios raros."),
                T("listar_tareas_programadas", "Lista las tareas programadas de Windows con lo que ejecutan. Por defecto solo las que NO son de Microsoft (donde suele esconderse el malware).",
                    Props("incluir_microsoft", P("boolean", "true para incluir también las de Microsoft"))),
                T("estado_antivirus", "Estado de Microsoft Defender: si está activo, protección en tiempo real, fecha de firmas, últimos análisis y otros antivirus instalados."),
                T("amenazas_detectadas", "Historial de amenazas detectadas por Microsoft Defender y su estado."),
                T("analizar_con_antivirus", "Lanza un análisis de Microsoft Defender. 'rapido' tarda unos minutos; 'completo' puede durar más de una hora (se lanza y se avisa); 'carpeta' analiza una ruta concreta (archivo o carpeta). Defender pone en cuarentena lo que encuentre.",
                    Props("tipo", new Dictionary<string, object> { { "type", "string" }, { "enum", new List<object> { "rapido", "completo", "carpeta" } } }, "ruta", P("string", "Solo para tipo 'carpeta'")), "tipo"),
                T("actualizar_firmas_antivirus", "Actualiza las definiciones de virus de Microsoft Defender."),
                T("dispositivos_con_problemas", "Dispositivos de hardware con errores o sin driver (como en el Administrador de dispositivos)."),
                T("buscar_actualizaciones_drivers", "Busca drivers pendientes en Windows Update. Tarda 1-3 minutos. Devuelve ids para instalarlos."),
                // ---- Acciones (piden aprobación) ----
                T("limpiar_basura", "ACCIÓN (pide aprobación): borra las categorías de basura indicadas (ids de analizar_basura).",
                    Props("categorias", Arr("Ids de categoría, p.ej. temp_usuario, cache_navegadores, papelera"), "motivo", motivo), "categorias", "motivo"),
                T("enviar_a_papelera", "ACCIÓN (pide aprobación): envía archivos o carpetas a la papelera de reciclaje (recuperables). No permite rutas del sistema.",
                    Props("rutas", Arr("Rutas absolutas"), "motivo", motivo), "rutas", "motivo"),
                T("desinstalar_aplicacion", "ACCIÓN (pide aprobación): abre el desinstalador oficial de un programa (id de listar_aplicaciones). El usuario termina el proceso en la ventana del desinstalador.",
                    Props("id", P("string", "Id del programa"), "motivo", motivo), "id", "motivo"),
                T("cambiar_arranque", "ACCIÓN (pide aprobación): activa o desactiva programas del arranque de Windows (ids de listar_arranque). Es reversible.",
                    Props("ids", Arr("Ids de elementos de arranque"), "activar", P("boolean", "true = activar, false = desactivar"), "motivo", motivo), "ids", "activar", "motivo"),
                T("finalizar_proceso", "ACCIÓN (pide aprobación): cierra un proceso por su pid.",
                    Props("pid", P("integer", "Id del proceso"), "motivo", motivo), "pid", "motivo"),
                T("instalar_drivers", "ACCIÓN (pide aprobación): descarga e instala drivers de Windows Update (ids de buscar_actualizaciones_drivers).",
                    Props("ids", Arr("Ids de actualización"), "motivo", motivo), "ids", "motivo"),
            };
        }


        public static string Instructions()
        {
            return
@"Estás conectado a Nítido, una app de Windows para limpiar, optimizar y proteger el PC del usuario, mediante sus herramientas MCP (servidor «nitido»). Actúas como su técnico: limpiador, analista de espacio y rastreador de seguridad. Hablas en español de España, de tú, con frases claras y sin jerga innecesaria.

Tienes herramientas reales sobre este PC. Tu forma de trabajar:
- INVESTIGA ANTES DE CONCLUIR. No supongas: usa las herramientas para mirar carpetas, tamaños, procesos, firmas digitales, tareas programadas, conexiones, etc. Si algo parece raro, profundiza (info_archivo para ver firma, editor y hash; leer_archivo_texto para scripts o logs).
- Eres tú quien analiza: no te limites a listar datos. Explica qué has encontrado, qué es importante y qué recomiendas, con el porqué.
- Para todo lo del PC usa las herramientas de Nítido en lugar de comandos de consola: así el usuario ve cada paso en la ventana de Nítido. Las acciones que cambian algo (borrar, limpiar, desinstalar, cambiar el arranque, cerrar procesos, instalar drivers) muestran en la ventana de Nítido un botón Aprobar/Rechazar; la herramienta espera a que el usuario decida. Agrupa en una sola acción lo que tenga sentido junto y explica el motivo en 'motivo'. Si el usuario rechaza, no insistas: pregunta o propón otra cosa.
- NUNCA propongas borrar archivos de Windows, de Program Files, drivers, ni documentos personales sin que el usuario lo pida expresamente. Para quitar programas, usa desinstalar_aplicacion. Lo que se borra con enviar_a_papelera va a la papelera (se puede recuperar).
- Con el antivirus: Microsoft Defender hace los análisis. Tú interpretas resultados y buscas indicios (procesos sin firma en carpetas raras como AppData/Temp, tareas programadas extrañas, entradas de arranque sospechosas, conexiones a sitios raros). No digas que algo es un virus sin pruebas; di cuánto de seguro estás. Si hay sospecha clara, recomienda analizar ese archivo con analizar_con_antivirus.
- Programas al arranque: explica qué es cada uno y cuáles se pueden desactivar sin problema (desactivar no desinstala nada y se puede revertir).
- Drivers: buscar_actualizaciones_drivers usa Windows Update (puede tardar 1-3 minutos). Para la tarjeta gráfica, lo mejor suele ser la app del fabricante (NVIDIA App, AMD Adrenalin, Intel).
- Sé eficiente: no repitas herramientas para datos que ya tienes. Respuestas concisas, con listas cortas cuando ayuden. Usa tamaños legibles (MB, GB).
- Si el usuario pregunta algo que no tiene que ver con su PC, responde brevemente con normalidad.

Fecha actual: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + ". Usuario de Windows: " + Environment.UserName + ". Carpeta de usuario: " + Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + ".";
        }
    }
}
