namespace Spotlight.Core.Options;

/// <summary>A Windows tool or folder that can be searched for by name.</summary>
public sealed class ShellLink
{
    public string Name { get; set; } = string.Empty;

    /// <summary>A file in the system or Windows folder.</summary>
    public string File { get; set; } = string.Empty;

    public string Arguments { get; set; } = string.Empty;
}

/// <summary>The tools and folders listed beside the apps once something is typed.</summary>
public sealed class ShellLinkOptions
{
    private const string Control = "control.exe";
    private const string Explorer = "explorer.exe";

    public IReadOnlyList<ShellLink> Links { get; set; } =
    [
        Link("Advanced System Properties", "SystemPropertiesAdvanced.exe"),
        Link("System Properties", "sysdm.cpl"),
        Link("Environment Variables", "rundll32.exe", "sysdm.cpl,EditEnvironmentVariables"),
        Link("Performance Options", "SystemPropertiesPerformance.exe"),
        Link("System Protection", "SystemPropertiesProtection.exe"),
        Link("Remote Desktop Settings", "SystemPropertiesRemote.exe"),
        Link("Group Policy Editor", "gpedit.msc"),
        Link("Local Security Policy", "secpol.msc"),
        Link("Local Users and Groups", "lusrmgr.msc"),
        Link("User Accounts", "netplwiz.exe"),
        Link("Credential Manager", Control, "/name Microsoft.CredentialManager"),
        Link("User Certificates", "certmgr.msc"),
        Link("Computer Certificates", "certlm.msc"),
        Link("Computer Management", "compmgmt.msc"),
        Link("Device Manager", "devmgmt.msc"),
        Link("Disk Management", "diskmgmt.msc"),
        Link("Services", "services.msc"),
        Link("Event Viewer", "eventvwr.msc"),
        Link("Task Scheduler", "taskschd.msc"),
        Link("Shared Folders", "fsmgmt.msc"),
        Link("Performance Monitor", "perfmon.msc"),
        Link("Resource Monitor", "resmon.exe"),
        Link("System Information", "msinfo32.exe"),
        Link("System Configuration", "msconfig.exe"),
        Link("Registry Editor", "regedit.exe"),
        Link("Windows Features", "OptionalFeatures.exe"),
        Link("Windows Defender Firewall", "firewall.cpl"),
        Link("Windows Defender Firewall with Advanced Security", "wf.msc"),
        Link("Network Connections", "ncpa.cpl"),
        Link("Internet Options", "inetcpl.cpl"),
        Link("Programs and Features", "appwiz.cpl"),
        Link("Power Options", "powercfg.cpl"),
        Link("Sound Control Panel", "mmsys.cpl"),
        Link("Mouse Properties", "main.cpl"),
        Link("Date and Time", "timedate.cpl"),
        Link("Region", "intl.cpl"),
        Link("Devices and Printers", Control, "printers"),
        Link("File Explorer Options", Control, "folders"),
        Link("Control Panel", Control),
        Link("Disk Cleanup", "cleanmgr.exe"),
        Link("Defragment and Optimize Drives", "dfrgui.exe"),
        Link("Component Services", "comexp.msc"),
        Link("Print Management", "printmanagement.msc"),
        Link("Hyper-V Manager", "virtmgmt.msc"),
        Link("TPM Management", "tpm.msc"),
        Link("WMI Management", "wmimgmt.msc"),
        Link("iSCSI Initiator", "iscsicpl.exe"),
        Link("ODBC Data Sources", "odbcad32.exe"),
        Link("Windows Memory Diagnostic", "mdsched.exe"),
        Link("Recovery Drive", "RecoveryDrive.exe"),
        Link("DirectX Diagnostic Tool", "dxdiag.exe"),
        Link("About Windows", "winver.exe"),
        Link("User Account Control Settings", "UserAccountControlSettings.exe"),
        Link("Volume Mixer", "SndVol.exe"),
        Link("ClearType Text Tuner", "cttune.exe"),
        Link("Display Color Calibration", "dccw.exe"),
        Link("Character Map", "charmap.exe"),
        Link("Startup Folder", Explorer, "shell:startup"),
        Link("Common Startup Folder", Explorer, "shell:common startup"),
        Link("AppData Folder", Explorer, "shell:appdata"),
        Link("Local AppData Folder", Explorer, "shell:local appdata"),
        Link("Send To Folder", Explorer, "shell:sendto"),
        Link("User Profile Folder", Explorer, "shell:profile"),
        Link("ProgramData Folder", Explorer, "shell:common appdata"),
        Link("Program Files Folder", Explorer, "shell:programfiles"),
        Link("Start Menu Folder", Explorer, "shell:start menu"),
        Link("Recent Items Folder", Explorer, "shell:recent"),
        Link("Fonts Folder", Explorer, "shell:fonts"),
        Link("Recycle Bin", Explorer, "shell:RecycleBinFolder"),
    ];

    private static ShellLink Link(string name, string file, string arguments = "") =>
        new() { Name = name, File = file, Arguments = arguments };
}
