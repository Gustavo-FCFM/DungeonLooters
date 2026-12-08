; ============================================================
; DungeonLooters.iss — la receta del INSTALADOR (Inno Setup 6)
;
; Arma un "Dungeon Looters Setup <versión>.exe" con una build de Windows adentro: instala el juego en
; Archivos de programa, con acceso directo en el menú Inicio (y en el escritorio si se marca), su
; desinstalador, y los .bat de varias ventanas si la build los trae.
;
; La aportó vampireduke en el pull request #3 (octubre de 2026, "Generador de executables Semi-auto").
; El 25 de noviembre de 2026 pasó a Tools/Installer (fuera de Assets: Unity no la necesita) y a tomar
; todo lo que cambia (nombre, .exe, versión, carpetas) desde afuera: no hay que tocarla en cada build.
;
; NO SE CORRE A MANO: la corre Unity desde "Mercenarios ▸ Build ▸ Hacer el instalador"
; (Assets/Scripts/Editor/MercInstallerBuild.cs), que le pasa estos valores con /D:
;   AppName     el nombre del juego (Product Name de la build)
;   AppExe      el .exe de la build ("Dungeon Looters.exe")
;   AppVersion  la versión (Project Settings ▸ Player ▸ Version)
;   SourceDir   la carpeta de la build (ruta completa)
;   OutputDir   dónde deja el instalador (Builds/Instaladores, que no se sube a git)
; Los de abajo son solo por si alguien la abre a mano en el compilador de Inno Setup.
; ============================================================

#ifndef AppName
  #define AppName "Dungeon Looters"
#endif
#ifndef AppExe
  #define AppExe AppName + ".exe"
#endif
#ifndef AppVersion
  #define AppVersion "0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\..\Builds\B11"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\Builds\Instaladores"
#endif

[Setup]
; El AppId es lo que Windows usa para saber que una versión nueva REEMPLAZA a la anterior (y no se
; instala al lado). No cambiarlo nunca.
AppId={{6E2B7C1A-3F4D-4B8E-9A5C-D1F0E7A2B9C4}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
WizardStyle=modern
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
SourceDir={#SourceDir}
OutputDir={#OutputDir}
OutputBaseFilename={#AppName} Setup {#AppVersion}
; Un juego de 64 bits: solo se instala en Windows de 64 bits (o Windows 11 en ARM), en la carpeta
; de 64 bits de Archivos de programa.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Deja elegir instalar solo para este usuario (sin pedir permisos de administrador).
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; La build entera, menos lo que Unity marca para NO repartir (la información de depuración de Burst
; y la copia de seguridad de IL2CPP) y los registros de las ventanas.
Source: "*"; DestDir: "{app}"; Excludes: "*_BurstDebugInformation_DoNotShip,*_BackUpThisFolder_ButDontShipItWithYourGame,*.log"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
; Los .bat de varias ventanas en una PC (ver CLAUDE.md, "Tres ventanas en una PC"), si la build los trae.
#if FileExists(AddBackslash(SourceDir) + "Showcase.bat")
Name: "{group}\{#AppName} - Showcase (3 ventanas)"; Filename: "{app}\Showcase.bat"; WorkingDir: "{app}"
#endif
#if FileExists(AddBackslash(SourceDir) + "Controles.bat")
Name: "{group}\{#AppName} - Varios controles"; Filename: "{app}\Controles.bat"; WorkingDir: "{app}"
#endif
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
