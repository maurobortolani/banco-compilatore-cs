// Banco F10 — compilatore C# da console (Roslyn in WebAssembly). Pagina senza interfaccia: il portale la apre in un
// iframe nascosto e le manda {id, sorgente, ingresso} con postMessage; risponde {id, ok, uscita, msCompila, msEsegui}.
// Non conserva niente e non vede niente del portale: riceve solo il testo del programma.
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
await builder.Build().RunAsync();

public static class Ponte
{
    [JSInvokable]
    public static string Esegui(string sorgente, string ingresso)
    {
        try
        {
            var e = Compilatore.Esegui(sorgente ?? "", ingresso ?? "");
            return System.Text.Json.JsonSerializer.Serialize(new { ok = e.Ok, uscita = e.Uscita, msCompila = e.MsCompila, msEsegui = e.MsEsegui });
        }
        catch (Exception x) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, uscita = "Errore interno del compilatore: " + x.Message, msCompila = 0L, msEsegui = 0L }); }
    }
}
