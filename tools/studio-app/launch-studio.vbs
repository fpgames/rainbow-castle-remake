Option Explicit
Dim fso, shell, scriptDir, launcherJs, nodeExe, candidates, i, cmd

Set fso = CreateObject("Scripting.FileSystemObject")
Set shell = CreateObject("WScript.Shell")

scriptDir = fso.GetParentFolderName(WScript.ScriptFullName)
launcherJs = fso.BuildPath(scriptDir, "launch-studio.mjs")

nodeExe = "node.exe"
candidates = Array( _
  "C:\Program Files\nodejs\node.exe", _
  "C:\Program Files (x86)\nodejs\node.exe", _
  shell.ExpandEnvironmentStrings("%LOCALAPPDATA%\Programs\node\node.exe") _
)
For i = 0 To UBound(candidates)
  If fso.FileExists(candidates(i)) Then
    nodeExe = candidates(i)
    Exit For
  End If
Next

cmd = """" & nodeExe & """ """ & launcherJs & """"
shell.Run cmd, 0, False
