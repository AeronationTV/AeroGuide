from pathlib import Path
import subprocess, shutil, struct, re, sys
root=Path(__file__).resolve().parent.parent
b=root/'build'; b.mkdir(exist_ok=True)
src=(root/'src/AeroGuide.cs').read_bytes()
(b/'embedded.h').write_text('static const unsigned char embedded_source[] = {\n'+',\n'.join(','.join(str(n) for n in src[i:i+32]) for i in range(0,len(src),32))+'\n};\nstatic const unsigned int embedded_source_len = sizeof(embedded_source);\n')
def run(*args): subprocess.run(args,cwd=b,check=True)
# Use the standard MinGW cross-compiler whenever installed (CI and developer PCs
# with MinGW). The GNU ELF/COFF conversion below is retained for minimal hosts.
mingw=shutil.which('x86_64-w64-mingw32-gcc')
if mingw:
    run(mingw,'-mwindows','-nostdlib','-fshort-wchar','-ffreestanding','-fno-builtin','-fno-stack-protector','-fno-asynchronous-unwind-tables','-fno-unwind-tables','-fno-ident','-O0','-I'+str(b),str(root/'src/launcher.c'),'-Wl,--entry,mainCRTStartup','-Wl,--image-base,0x140000000','-Wl,--dynamicbase,--nxcompat,--high-entropy-va','-s','-o',str(root/'AeroGuide.exe'),'-lkernel32','-luser32')
    subprocess.run([sys.executable,str(root/'src/embed_icon.py'),str(root/'AeroGuide.exe'),str(root/'assets/AeroGuide.ico')],check=True)
    sys.exit(0)
def implib(dll, funcs):
  base=dll.lower().replace('.dll','')
  (b/(base+'.s')).write_text('.text\n'+''.join('.global '+n+'\n'+n+': ret\n' for n in funcs))
  (b/(base+'.def')).write_text('LIBRARY '+dll+'\nEXPORTS\n'+'\n'.join(' '+n for n in funcs)+'\n')
  run('as','--64','-o',base+'.elf',base+'.s')
  run('objcopy','-O','pe-x86-64',base+'.elf',base+'.o')
  run('ld','-mi386pep','--dll','--entry','0','--out-implib','lib'+base+'.a','-o',dll,base+'.o',base+'.def')
implib('KERNEL32.dll','GetEnvironmentVariableW GetModuleFileNameW GetWindowsDirectoryW CreateDirectoryW GetFileAttributesW CreateFileW WriteFile CloseHandle CreateProcessW WaitForSingleObject GetExitCodeProcess DeleteFileW ExitProcess'.split())
implib('USER32.dll',['MessageBoxW'])
run('gcc','-mabi=ms','-fshort-wchar','-ffreestanding','-fno-builtin','-fno-stack-protector','-fno-asynchronous-unwind-tables','-fno-ident','-fPIC','-O0','-I'+str(b),'-c',str(root/'src/launcher.c'),'-o','launcher.elf')
run('objcopy','-O','pe-x86-64','-R','.note.GNU-stack','-R','.comment','launcher.elf','launcher.o')
# GNU objcopy mishandles ELF section-symbol PC-relative relocations when
# converting to COFF. Correct those records using the ELF addends.
obj=b/'launcher.o'; data=bytearray(obj.read_bytes())
elf_reloc=subprocess.check_output(['readelf','-rW',str(b/'launcher.elf')],text=True)
coff_syms=subprocess.check_output(['objdump','-t',str(obj)],text=True)
symbol_idx={m.group(2):int(m.group(1)) for m in re.finditer(r'^\[\s*(\d+)\].*?0x[0-9a-f]+\s+(\S+)\s*$',coff_syms,re.M)}
section_count=struct.unpack_from('<H',data,2)[0]
for i in range(section_count):
    section=20+i*40
    if data[section:section+8].rstrip(b'\0')!=b'.text': continue
    raw,rel=struct.unpack_from('<II',data,section+20)
    count=struct.unpack_from('<H',data,section+32)[0]
    reloc_by_offset={struct.unpack_from('<I',data,rel+j*10)[0]:rel+j*10 for j in range(count)}
    for m in re.finditer(r'^([0-9a-f]+)\s+[0-9a-f]+\s+R_X86_64_PC32\s+[0-9a-f]+\s+(\.bss|\.rodata)\s+([-+])\s+([0-9a-f]+)',elf_reloc,re.M):
        offset=int(m.group(1),16); symbol='home' if m.group(2)=='.bss' else 'embedded_source'
        addend=int(m.group(4),16)*(1 if m.group(3)=='+' else -1)
        struct.pack_into('<I',data,reloc_by_offset[offset]+4,symbol_idx[symbol])
        struct.pack_into('<H',data,reloc_by_offset[offset]+8,4)
        struct.pack_into('<i',data,raw+offset,addend+4)
obj.write_bytes(data)
run('ld','-mi386pep','--subsystem','windows','--entry','mainCRTStartup','--image-base','0x140000000','--dynamicbase','--nxcompat','--high-entropy-va','--strip-all','-o',str(root/'AeroGuide.exe'),'launcher.o','libkernel32.a','libuser32.a')

# Embed the original AeroGuide icon into Explorer and shortcut resources.
subprocess.run([sys.executable,str(root/"src/embed_icon.py"),str(root/"AeroGuide.exe"),str(root/"assets/AeroGuide.ico")],check=True)
