#define UNICODE
#define _UNICODE
#include <windows.h>
#include <shellapi.h>
#include <stdio.h>
#pragma comment(lib,"advapi32.lib")
#pragma comment(lib,"user32.lib")
#pragma comment(lib,"shell32.lib")

int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR arg,int){
    DWORD release=0,sz=sizeof(release),start=0;
    LONG net=RegGetValueW(HKEY_LOCAL_MACHINE,L"SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full",L"Release",RRF_RT_REG_DWORD|RRF_SUBKEY_WOW6464KEY,NULL,&release,&sz);
    sz=sizeof(start);
    LONG bus=RegGetValueW(HKEY_LOCAL_MACHINE,L"SYSTEM\\CurrentControlSet\\Services\\ViGEmBus",L"Start",RRF_RT_REG_DWORD,NULL,&start,&sz);
    SYSTEM_INFO info={};GetNativeSystemInfo(&info);
    bool x64=info.wProcessorArchitecture==PROCESSOR_ARCHITECTURE_AMD64;
    bool ok=net==ERROR_SUCCESS && release>=528040;
    wchar_t path[MAX_PATH+64]={};
    GetWindowsDirectoryW(path,MAX_PATH);
    wcscat_s(path,L"\\Microsoft.NET\\Framework64\\v4.0.30319\\WPF\\PresentationFramework.dll");
    bool wpf=GetFileAttributesW(path)!=INVALID_FILE_ATTRIBUTES;
    if(!wcscmp(arg,L"--check"))return x64&&ok&&wpf?0:1;
    wchar_t content[1024];
    const wchar_t* action=!x64?L"此版本面向 Windows 11 x64。":!ok?L"是否打开微软 .NET Framework 运行时下载页？":!wpf?L"WPF 文件缺失。是否打开微软系统文件修复指南？":L"基础组件已就绪。若 ArcPad 无法启动，是否打开微软系统文件修复指南？";
    swprintf_s(content,L"系统架构     %s\n.NET Framework     %s\nWPF 核心文件     %s\nViGEmBus 服务     %s\n\n驱动仅用于 Xbox 和混合模式。可在 ArcPad 的「环境检测」中安装随附的驱动。\n\n%s",
        x64?L"x64":L"非 x64",!ok?L"未确认 4.8 或以上版本":release>=533320?L"4.8.1 或更高":L"4.8",wpf?L"存在":L"未找到",bus==ERROR_SUCCESS?(start==4?L"已禁用":L"已注册，连接状态请在主程序检查"):bus==ERROR_FILE_NOT_FOUND?L"未安装":L"未确认",action);
    if(MessageBoxW(NULL,content,L"ArcPad  ·  独立启动诊断",MB_ICONINFORMATION|(x64?MB_YESNO|MB_DEFBUTTON2:MB_OK))==IDYES){
        auto url=ok?L"https://support.microsoft.com/zh-cn/windows/experience/backup-recovery/use-the-system-file-checker-tool-to-repair-missing-or-corrupted-system-files":L"https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48";
        if((INT_PTR)ShellExecuteW(NULL,L"open",url,NULL,NULL,SW_SHOWNORMAL)<=32)MessageBoxW(NULL,url,L"请在浏览器中打开",MB_OK);
    }
    return 0;
}
