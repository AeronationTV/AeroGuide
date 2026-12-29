/* Linux-only loader harness for the generated Windows PE: maps its sections,
   resolves system imports to MS-ABI test doubles and executes the entry point.
   This verifies the actual machine code and embedded-source extraction, not the
   behavior of Windows or the separate .NET application. */
#define _GNU_SOURCE
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>
#include <assert.h>
typedef uint16_t W;
#define MS __attribute__((ms_abi))
static int core_exists, compile_started, compiled, launched, source_written, mode;
static char expected_path[1024];static unsigned char* expected;static size_t expected_len;
static char *ascii(const W*s){static char buf[32768];int i=0;while(s&&s[i]&&i<32766){buf[i]=(char)s[i];i++;}buf[i]=0;return buf;}
static unsigned put(W*d,const char*s){unsigned i=0;while(s[i]){d[i]=(W)s[i];i++;}d[i]=0;return i;}
static unsigned MS env(const W*n,W*d,unsigned len){assert(!strcmp(ascii(n),"LOCALAPPDATA"));return put(d,"C:\\Users\\Test\\AppData\\Local");}
static unsigned MS module(void*h,W*d,unsigned len){return put(d,"C:\\Users\\Test\\Documents\\AeroGuide.exe");}
static unsigned MS win(W*d,unsigned len){return put(d,"C:\\Windows");}
static int MS dir(const W*p,void*a){assert(strstr(ascii(p),"AeroGuide"));return 1;}
static unsigned MS attrs(const W*p){char*s=ascii(p);if(strstr(s,"csc.exe"))return 0x80;if(strstr(s,"AeroGuide.Core.exe"))return core_exists?0x80:0xffffffff;return 0xffffffff;}
static void* MS file(const W*p,unsigned access,unsigned share,void*sa,unsigned disp,unsigned flags,void*templ){assert(disp==2);char*s=ascii(p);return strstr(s,".cs")?(void*)0x11:(void*)0x12;}
static int MS writef(void*h,const void*data,unsigned n,unsigned*w,void*ov){assert(h==(void*)0x11);assert(n==expected_len);assert(!memcmp(data,expected,n));*w=n;source_written=1;return 1;}
static int MS closeh(void*h){return 1;}
static int MS create(const W*app,W*cmd,void*a,void*b,int inherit,unsigned flags,void*envp,const W*cwd,void*si,void*pi){
 char ap[4096];strcpy(ap,ascii(app));char c[32768];strcpy(c,ascii(cmd));assert(strstr(ascii(cwd),"\\AeroGuide\\bin-v5.2.0"));
 assert(strstr(c,ap));if(strstr(ap,"csc.exe")){
   assert(source_written && strstr(c,"/target:winexe") && strstr(c,"/platform:x64")&&strstr(c,"System.Windows.Forms.dll")&&strstr(c,"System.IO.Compression.dll")&&strstr(c,"AeroGuide.cs"));
   assert(flags==0x08000000);assert(inherit);compile_started=1;compiled=mode!=2;core_exists=compiled;
 }else {assert(core_exists);assert(!flags);assert(strstr(c,"--launcher")&&strstr(c,"Documents\\AeroGuide.exe"));launched=1;}
 ((void**)pi)[0]=(void*)0x21;((void**)pi)[1]=(void*)0x22;return 1;
}
static unsigned MS waitf(void*h,unsigned ms){assert(compile_started);return 0;}
static int MS code(void*h,unsigned*c){*c=compiled?0:1;return 1;}
static int MS del(const W*p){assert(strstr(ascii(p),"AeroGuide.Core.exe"));return 1;}
static int MS msg(void*w,const W*m,const W*title,unsigned flags){printf("MessageBox: %s\n",ascii(m));assert(mode==2);return 1;}
static void MS quit(unsigned c){
 if(mode==2){assert(c==1&&!launched&&source_written&&compile_started);}
 else if(mode==1){assert(c==0&&launched&&!source_written&&!compile_started);}
 else{assert(c==0&&launched&&source_written&&compile_started&&compiled);}
 printf("PASS: mode %d (actual PE entry executed via Win32 test doubles)\n",mode);exit(0);
}
static void* resolve(const char*n){
 #define F(name,fn) if(!strcmp(n,name))return (void*)fn
 F("GetEnvironmentVariableW",env);F("GetModuleFileNameW",module);F("GetWindowsDirectoryW",win);F("CreateDirectoryW",dir);F("GetFileAttributesW",attrs);F("CreateFileW",file);F("WriteFile",writef);F("CloseHandle",closeh);F("CreateProcessW",create);F("WaitForSingleObject",waitf);F("GetExitCodeProcess",code);F("DeleteFileW",del);F("MessageBoxW",msg);F("ExitProcess",quit);
 fprintf(stderr,"unknown import %s\n",n);abort();
}
static uint16_t u16(unsigned char*p){uint16_t n;memcpy(&n,p,2);return n;}
static uint32_t u32(unsigned char*p){uint32_t n;memcpy(&n,p,4);return n;}
static uint64_t u64(unsigned char*p){uint64_t n;memcpy(&n,p,8);return n;}
static unsigned char *readall(const char*p,size_t *n){FILE*f=fopen(p,"rb");assert(f);fseek(f,0,SEEK_END);*n=ftell(f);rewind(f);unsigned char*b=malloc(*n);assert(fread(b,1,*n,f)==*n);fclose(f);return b;}
int main(int argc,char**argv){
 assert(argc==4);mode=atoi(argv[3]);core_exists=mode==1;size_t size;expected=readall(argv[2],&expected_len);unsigned char*b=readall(argv[1],&size);
 assert(u16(b)==0x5a4d);unsigned char*pe=b+u32(b+0x3c);assert(u32(pe)==0x4550&&u16(pe+4)==0x8664);
 unsigned char*opt=pe+24;assert(u16(opt)==0x20b);uint32_t entry=u32(opt+16),imagesize=u32(opt+56);unsigned char*map=mmap(NULL,imagesize,PROT_READ|PROT_WRITE|PROT_EXEC,MAP_PRIVATE|MAP_ANONYMOUS,-1,0);assert(map!=MAP_FAILED);
 unsigned char*sect=opt+u16(pe+20);for(int i=0;i<u16(pe+6);i++,sect+=40){uint32_t rva=u32(sect+12),len=u32(sect+16),off=u32(sect+20);if(len)memcpy(map+rva,b+off,len);}
 uint32_t imports=u32(opt+120);for(unsigned char*d=map+imports;u32(d);d+=20){uint64_t *names=(uint64_t*)(map+u32(d)),*iat=(uint64_t*)(map+u32(d+16));while(*names){const char*n=(char*)(map+*names+2);*iat=(uint64_t)resolve(n);names++;iat++;}}
 void(MS *start)(void)=(void*)(map+entry);start();return 99;
}
