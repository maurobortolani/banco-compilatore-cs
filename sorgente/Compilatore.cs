// Prova S4: compila ed esegue un programma C# da console dentro il browser (Roslyn in WebAssembly).
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

public static class Compilatore
{
    const string USING = "global using System; global using System.Collections.Generic; global using System.Linq;";
    // Il codice dell'allievo gira sullo stesso filo della pagina: un ciclo senza fine la bloccherebbe.
    // Ogni ciclo chiama Guardia.Giro(), che si ferma dopo 5 s.
    const string GUARDIA = @"public static class Guardia {
        public static System.Diagnostics.Stopwatch Orologio = new();
        static int n;
        public static void Giro() { if (++n % 4096 == 0 && Orologio.ElapsedMilliseconds > 5000)
            throw new System.TimeoutException(""Il programma gira da più di 5 secondi: c'è un ciclo senza fine?""); } }
    public static class Ingresso { public static System.IO.StringReader Testo = new(""""); public static string ReadLine() => Testo.ReadLine(); }";

    static readonly HashSet<string> Servono = new() { "System.Runtime", "System.Console", "System.Linq", "System.Collections", "System.Runtime.Extensions", "netstandard", "System.Private.CoreLib" };
    public static Action<string> Log = _ => { };
    public static string Minima()
    {
        Log("M1");
        var c = CSharpCompilation.Create("m", new[] { CSharpSyntaxTree.ParseText("class P { static void Main() {} }") },
            Basic.Reference.Assemblies.Net100.References.All.Where(r => Servono.Contains(Path.GetFileNameWithoutExtension(r.FilePath ?? r.Display ?? ""))).ToArray(),
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, concurrentBuild: false));
        Log("M2 creata");
        var n = c.GetDiagnostics().Length;
        Log("M3 diagnostica " + n);
        using var ms = new MemoryStream(); var ok = c.Emit(ms).Success;
        return $"minima: diagnostica {n}, emit {ok}, {ms.Length} byte";
    }
    public record Esito(bool Ok, string Uscita, long MsCompila, long MsEsegui);

    public static Esito Esegui(string sorgente, string ingresso)
    {
        var ore = Stopwatch.StartNew();
        var opz = new CSharpParseOptions(LanguageVersion.Latest);
        var albero = CSharpSyntaxTree.ParseText(sorgente, opz, "Program.cs");
        var comuni = new[] { CSharpSyntaxTree.ParseText(USING, opz), CSharpSyntaxTree.ParseText(GUARDIA, opz) };
        var opzComp = new CSharpCompilationOptions(OutputKind.ConsoleApplication, optimizationLevel: OptimizationLevel.Release, concurrentBuild: false);
        Log("1 parse");
        // solo le librerie che servono agli esercizi da console: meno metadati da leggere
        var refs = Basic.Reference.Assemblies.Net100.References.All.Where(r => Servono.Contains(Path.GetFileNameWithoutExtension(r.FilePath ?? r.Display ?? ""))).ToArray();

        Log("2 refs " + refs.Length);
        // 1. errori sul testo originale (numeri di riga giusti)
        var prima = CSharpCompilation.Create("allievo", comuni.Append(albero), refs, opzComp);
        Log("2b creata");
        var errori = prima.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Log("3 diagnostica " + errori.Count);
        if (errori.Count > 0)
            return new(false, string.Join("\n", errori.Take(10).Select(d =>
                $"Riga {d.Location.GetLineSpan().StartLinePosition.Line + 1}: {d.GetMessage(CultureInfo.GetCultureInfo("it-IT"))} ({d.Id})")), ore.ElapsedMilliseconds, 0);

        // 2. stesso testo con la guardia nei cicli, poi in memoria
        var conGuardia = albero.WithRootAndOptions(new Guardiano().Visit(albero.GetRoot()), opz);
        var comp = prima.ReplaceSyntaxTree(albero, conGuardia);
        using var ms = new MemoryStream();
        var emesso = comp.Emit(ms);
        if (!emesso.Success) return new(false, "Errore interno: " + string.Join("\n", emesso.Diagnostics), ore.ElapsedMilliseconds, 0);
        Log("4 emesso");
        var msCompila = ore.ElapsedMilliseconds;

        Log("5 carico");
        var asm = Assembly.Load(ms.ToArray());
        var uscita = new StringWriter();
        var vecchiaOut = Console.Out;
        Console.SetOut(uscita);
        // nel browser Console.In non esiste: Console.ReadLine() è riscritto in Ingresso.ReadLine()
        asm.GetType("Ingresso")!.GetField("Testo")!.SetValue(null, new StringReader(ingresso));
        var g = asm.GetType("Guardia")!.GetField("Orologio")!;
        ((Stopwatch)g.GetValue(null)!).Restart();
        ore.Restart();
        try
        {
            var main = asm.EntryPoint!;
            main.Invoke(null, main.GetParameters().Length == 0 ? null : new object[] { Array.Empty<string>() });
        }
        catch (TargetInvocationException e) { uscita.WriteLine($"\n[Errore durante l'esecuzione] {e.InnerException?.Message}"); }
        finally { Console.SetOut(vecchiaOut); }
        return new(true, uscita.ToString(), msCompila, ore.ElapsedMilliseconds);
    }

    class Guardiano : CSharpSyntaxRewriter
    {
        static readonly StatementSyntax Giro = SyntaxFactory.ParseStatement("global::Guardia.Giro();");
        static StatementSyntax Avvolgi(StatementSyntax corpo) =>
            corpo is BlockSyntax b ? b.WithStatements(b.Statements.Insert(0, Giro)) : SyntaxFactory.Block(Giro, corpo);
        static readonly ExpressionSyntax Leggi = SyntaxFactory.ParseExpression("global::Ingresso.ReadLine()");
        public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax n)
        {
            var v = (InvocationExpressionSyntax)base.VisitInvocationExpression(n)!;
            var nome = v.Expression.ToString().Replace(" ", "");
            return v.ArgumentList.Arguments.Count == 0 && (nome == "Console.ReadLine" || nome == "System.Console.ReadLine") ? Leggi.WithTriviaFrom(v) : v;
        }
        public override SyntaxNode? VisitWhileStatement(WhileStatementSyntax n) { var v = (WhileStatementSyntax)base.VisitWhileStatement(n)!; return v.WithStatement(Avvolgi(v.Statement)); }
        public override SyntaxNode? VisitDoStatement(DoStatementSyntax n) { var v = (DoStatementSyntax)base.VisitDoStatement(n)!; return v.WithStatement(Avvolgi(v.Statement)); }
        public override SyntaxNode? VisitForStatement(ForStatementSyntax n) { var v = (ForStatementSyntax)base.VisitForStatement(n)!; return v.WithStatement(Avvolgi(v.Statement)); }
        public override SyntaxNode? VisitForEachStatement(ForEachStatementSyntax n) { var v = (ForEachStatementSyntax)base.VisitForEachStatement(n)!; return v.WithStatement(Avvolgi(v.Statement)); }
    }
}
