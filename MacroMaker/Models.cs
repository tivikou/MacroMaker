using System.Collections.ObjectModel;
namespace MacroMaker;
public enum ActionKind { Key, Text, Pause }
public sealed class MacroAction { public ActionKind Kind {get;set;} public string Value {get;set;} = ""; public int DelayMs {get;set;} = 500; public override string ToString()=>Kind switch { ActionKind.Key => "Touche : "+Value, ActionKind.Text => "Texte : "+Value, _ => $"Pause : {DelayMs} ms" }; }
public sealed class MacroDefinition { public Guid Id {get;set;}=Guid.NewGuid(); public string Name {get;set;}="Nouvelle macro"; public string Shortcut {get;set;}=""; public ObservableCollection<MacroAction> Actions {get;set;}=new(); }
