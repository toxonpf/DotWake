using System.Reflection;

[assembly: AssemblyProduct("DotWake")]
[assembly: AssemblyCompany("DotWake")]
#if DOTWAKE_LISTENER
[assembly: AssemblyTitle("DotWake Voice Listener")]
[assembly: AssemblyDescription("Local voice recognition for DotWake")]
#elif DOTWAKE_PANEL
[assembly: AssemblyTitle("DotWake Call Panel")]
[assembly: AssemblyDescription("Floating call controls for DotWake")]
#elif DOTWAKE_TRAY
[assembly: AssemblyTitle("DotWake Tray")]
[assembly: AssemblyDescription("Notification area controls for DotWake")]
#elif DOTWAKE_STATE
[assembly: AssemblyTitle("DotWake Call State")]
[assembly: AssemblyDescription("Reads ChatGPT call state for DotWake")]
#elif DOTWAKE_CONTROL
[assembly: AssemblyTitle("DotWake Call Control")]
[assembly: AssemblyDescription("Controls ChatGPT calls for DotWake")]
#elif DOTWAKE_PARK
[assembly: AssemblyTitle("DotWake Window Helper")]
[assembly: AssemblyDescription("ChatGPT window placement for DotWake")]
#elif DOTWAKE_REFRESH
[assembly: AssemblyTitle("DotWake Window Refresh")]
[assembly: AssemblyDescription("Restores ChatGPT window controls for DotWake")]
#elif DOTWAKE_SETUP
[assembly: AssemblyTitle("DotWake Setup")]
[assembly: AssemblyDescription("Installs and updates DotWake")]
#else
[assembly: AssemblyTitle("DotWake")]
[assembly: AssemblyDescription("Launch DotWake and its voice listener")]
#endif