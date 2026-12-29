/* Native x64 Windows bootstrap. The first launch builds the embedded C# source
   with Windows' in-box .NET Framework compiler. No downloads or admin access. */
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned short WCHAR;
typedef void *HANDLE;
typedef void *LPVOID;
typedef unsigned long long UPTR;
#define INVALID_HANDLE ((HANDLE)(UPTR)-1)
#define WINAPI __attribute__((ms_abi))
typedef struct {unsigned int nLength;void* lpSecurityDescriptor;int bInheritHandle;} SECURITY_ATTRIBUTES;
typedef struct {
 unsigned int cb; WCHAR *lpReserved,*lpDesktop,*lpTitle;
 unsigned int dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags;
 unsigned short wShowWindow, cbReserved2; unsigned char *lpReserved2; HANDLE hStdInput,hStdOutput,hStdError;
} STARTUPINFOW;
typedef struct {HANDLE hProcess,hThread;unsigned int dwProcessId,dwThreadId;} PROCESS_INFORMATION;
extern unsigned int WINAPI GetEnvironmentVariableW(const WCHAR*,WCHAR*,unsigned int);
extern unsigned int WINAPI GetModuleFileNameW(void*,WCHAR*,unsigned int);
extern unsigned int WINAPI GetWindowsDirectoryW(WCHAR*,unsigned int);
extern BOOL WINAPI CreateDirectoryW(const WCHAR*,SECURITY_ATTRIBUTES*);
extern unsigned int WINAPI GetFileAttributesW(const WCHAR*);
extern HANDLE WINAPI CreateFileW(const WCHAR*,unsigned int,unsigned int,SECURITY_ATTRIBUTES*,unsigned int,unsigned int,HANDLE);
extern BOOL WINAPI WriteFile(HANDLE,const void*,unsigned int,unsigned int*,void*);
extern BOOL WINAPI CloseHandle(HANDLE);
extern BOOL WINAPI CreateProcessW(const WCHAR*,WCHAR*,void*,void*,BOOL,unsigned int,void*,const WCHAR*,STARTUPINFOW*,PROCESS_INFORMATION*);
extern unsigned int WINAPI WaitForSingleObject(HANDLE,unsigned int);
extern BOOL WINAPI GetExitCodeProcess(HANDLE,unsigned int*);
extern BOOL WINAPI DeleteFileW(const WCHAR*);
extern void WINAPI ExitProcess(unsigned int);
extern int WINAPI MessageBoxW(void*,const WCHAR*,const WCHAR*,unsigned int);
#include "embedded.h"
static WCHAR home[4096],dir[4096],source[4096],core[4096],compiler[4096],logfile[4096],command[16384],errorbuf[8192],launcher[4096];
#define W(x) ((const WCHAR*)L##x)
static void cp(WCHAR*d,const WCHAR*s){while((*d++=*s++));}
static void add(WCHAR*d,const WCHAR*s){while(*d)d++;cp(d,s);}
static void quote(WCHAR*d,const WCHAR*s){add(d,W("\""));add(d,s);add(d,W("\""));}
static void childpath(WCHAR*d,const WCHAR*base,const WCHAR*tail){cp(d,base);add(d,tail);}
static void zero(void *p,unsigned int n){unsigned char *c=p;while(n--)*c++=0;}
static int exists(const WCHAR*p){unsigned int a=GetFileAttributesW(p);return a!=0xffffffffU && !(a&16);}
static void fail(const WCHAR *message){MessageBoxW(0,message,W("AeroGuide"),0x10);ExitProcess(1);}
static int execute(const WCHAR*exe,WCHAR*cmd,int compile,HANDLE log){
 STARTUPINFOW si;PROCESS_INFORMATION pi;zero(&si,sizeof(si));zero(&pi,sizeof(pi));si.cb=sizeof(si);
 if(compile&&log!=INVALID_HANDLE){si.dwFlags=0x100;si.hStdOutput=log;si.hStdError=log;si.hStdInput=0;}
 if(!CreateProcessW(exe,cmd,0,0,compile&&log!=INVALID_HANDLE,compile?0x08000000:0,0,dir,&si,&pi))return 0;
 CloseHandle(pi.hThread);
 if(compile){unsigned int code=1;WaitForSingleObject(pi.hProcess,0xffffffffU);GetExitCodeProcess(pi.hProcess,&code);CloseHandle(pi.hProcess);return code==0;}
 CloseHandle(pi.hProcess);return 1;
}
void mainCRTStartup(void){
 unsigned int len=GetEnvironmentVariableW(W("LOCALAPPDATA"),home,4096);
 if(len==0||len>=3500)fail(W("AeroGuide could not locate your local app data folder."));
 childpath(dir,home,W("\\AeroGuide"));CreateDirectoryW(dir,0);
 add(dir,W("\\bin-v5.2.0"));CreateDirectoryW(dir,0);
 childpath(source,dir,W("\\AeroGuide.cs"));childpath(core,dir,W("\\AeroGuide.Core.exe"));childpath(logfile,dir,W("\\build.log"));
 if(!exists(core)){
  HANDLE file=CreateFileW(source,0x40000000,0,0,2,0x80,0);
  unsigned int written=0;
  if(file==INVALID_HANDLE)fail(W("Could not write the AeroGuide application source."));
  BOOL ok=WriteFile(file,embedded_source,embedded_source_len,&written,0);CloseHandle(file);
  if(!ok||written!=embedded_source_len)fail(W("Could not write all of the AeroGuide application source."));
  len=GetWindowsDirectoryW(compiler,4096);if(len==0||len>=3500)fail(W("Could not locate Windows."));
  add(compiler,W("\\Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe"));
  if(!exists(compiler))fail(W("AeroGuide requires the Windows 11 built-in .NET Framework 4.8 compiler. Enable or repair .NET Framework in Windows Features."));
  SECURITY_ATTRIBUTES sa;zero(&sa,sizeof(sa));sa.nLength=sizeof(sa);sa.bInheritHandle=1;
  HANDLE log=CreateFileW(logfile,0x40000000,1,&sa,2,0x80,0);
  command[0]=0;quote(command,compiler);add(command,W(" /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.IO.Compression.dll /out:"));quote(command,core);add(command,W(" "));quote(command,source);
  int built=execute(compiler,command,1,log);if(log!=INVALID_HANDLE)CloseHandle(log);
  if(!built||!exists(core)){DeleteFileW(core);cp(errorbuf,W("The one-time AeroGuide build failed. Please send this log to the developer:\r\n\r\n"));add(errorbuf,logfile);fail(errorbuf);}
 }
 command[0]=0;quote(command,core);
 len=GetModuleFileNameW(0,launcher,4096);if(len>0&&len<4096){add(command,W(" --launcher "));quote(command,launcher);}
 if(!execute(core,command,0,0))fail(W("Could not start AeroGuide. Remove the AeroGuide\\bin-v5.2.0 folder in LocalAppData and retry."));
 ExitProcess(0);
}
