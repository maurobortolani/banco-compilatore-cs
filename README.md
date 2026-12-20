# Banco — compilatore C# da console

Compilatore C# (Roslyn, .NET 10.0.16) in WebAssembly per gli esercizi da console del portale didattico Banco
(IAL FVG Pordenone). La pagina non ha interfaccia: il portale la apre in un iframe nascosto e le manda il testo del
programma e l'ingresso; lei risponde con l'uscita. Non salva niente e non riceve dati degli allievi.

Sorgenti in `sorgente/`. Ricostruzione: `dotnet publish -c Release`, poi il contenuto di `wwwroot/` qui.
