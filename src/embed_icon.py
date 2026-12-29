"""Embed a traditional multi-resolution ICO as RT_ICON and RT_GROUP_ICON
resources in this project's native PE32+ launcher. No external resource compiler.
"""
from pathlib import Path
import struct, sys

def align(n,a): return (n+a-1)//a*a
def u16(b,o): return struct.unpack_from('<H',b,o)[0]
def u32(b,o): return struct.unpack_from('<I',b,o)[0]
def put16(b,o,n): struct.pack_into('<H',b,o,n)
def put32(b,o,n): struct.pack_into('<I',b,o,n)

def read_ico(ico):
    reserved,typ,count=struct.unpack_from('<HHH',ico)
    assert (reserved,typ)==(0,1) and 0<count<=32
    images=[];group=bytearray(struct.pack('<HHH',0,1,count))
    for i in range(count):
        w,h,colors,rsv,planes,bits,size,off=struct.unpack_from('<BBBBHHII',ico,6+i*16)
        assert rsv==0 and off>=6+count*16 and off+size<=len(ico) and size>0
        images.append(ico[off:off+size])
        group+=struct.pack('<BBBBHHIH',w,h,colors,rsv,planes,bits,size,i+1)
    return images,bytes(group)

def resource_blob(ico,rva):
    images,group=read_ico(ico)
    tree={3:{i+1:{1033:img} for i,img in enumerate(images)},14:{1:{1033:group}}}
    dirs=[];leaves=[];size=0
    def reserve(node):
        nonlocal size
        off=size;size+=16+8*len(node);dirs.append((off,node,[]))
        row=dirs[-1][2]
        for name,val in sorted(node.items()):
            if isinstance(val,dict):
                child=reserve(val)
                row.append((name,child|0x80000000))
            else:
                child=size;size+=16;leaves.append((child,val));row.append((name,child))
        return off
    assert reserve(tree)==0
    data=bytearray(align(size,4))
    for off,node,row in dirs:
        struct.pack_into('<IIHHHH',data,off,0,0,0,0,0,len(row))
        for j,(key,value) in enumerate(row):struct.pack_into('<II',data,off+16+j*8,key,value)
    for off,payload in leaves:
        address=len(data)
        struct.pack_into('<IIII',data,off,rva+address,len(payload),0,0)
        data+=payload
        data+=b'\0'*(align(len(data),4)-len(data))
    return bytes(data)

def embed(pe,ico):
    b=bytearray(pe)
    peoff=u32(b,0x3c);assert b[peoff:peoff+4]==b'PE\0\0'
    coff=peoff+4;n=u16(b,coff+2);opt=coff+20;assert u16(b,opt)==0x20b
    optsz=u16(b,coff+16);sect=opt+optsz;assert u32(b,opt+128)==0 and u32(b,opt+132)==0
    sa,fa=u32(b,opt+32),u32(b,opt+36)
    headers=u32(b,opt+60);assert sect+40*(n+1)<=headers
    rva=align(max(u32(b,sect+i*40+12)+max(u32(b,sect+i*40+8),u32(b,sect+i*40+16)) for i in range(n)),sa)
    resource=resource_blob(ico,rva);raw=align(len(b),fa);rawsize=align(len(resource),fa)
    b+=b'\0'*(raw-len(b));b+=resource;b+=b'\0'*(rawsize-len(resource))
    struct.pack_into('<8sIIIIIIHHI',b,sect+40*n,b'.rsrc\0\0\0',len(resource),rva,rawsize,raw,0,0,0,0,0x40000040)
    put16(b,coff+2,n+1);put32(b,opt+8,u32(b,opt+8)+rawsize)
    put32(b,opt+56,align(rva+len(resource),sa))
    put32(b,opt+128,rva);put32(b,opt+132,len(resource))
    # PE checksum is optional for a user-mode executable. Recalculate for consistency.
    put32(b,opt+64,0)
    checksum=0
    for off in range(0,len(b)-1,2):
        checksum=(checksum+u16(b,off));checksum=(checksum&0xffff)+(checksum>>16)
    if len(b)%2:checksum+=b[-1]
    checksum=(checksum&0xffff)+(checksum>>16)
    put32(b,opt+64,(checksum+len(b))&0xffffffff)
    return bytes(b)

def verify(pe,ico):
    p=u32(pe,0x3c)+24;sect=p+u16(pe,p-4);start=u32(pe,p+128);length=u32(pe,p+132)
    sn=u16(pe,p-18)
    def rva_to_raw(rva):
        for i in range(sn):
            o=sect+40*i;v=u32(pe,o+12);n=max(u32(pe,o+8),u32(pe,o+16))
            if v<=rva<v+n:return u32(pe,o+20)+rva-v
        raise AssertionError(rva)
    base=rva_to_raw(start);blob=pe[base:base+length]
    def walk(off,keys):
        count=u16(blob,off+14);out={}
        for i in range(count):
            id,ptr=struct.unpack_from('<II',blob,off+16+8*i)
            if ptr&0x80000000:out.update(walk(ptr&0x7fffffff,keys+(id,)))
            else:
                rva,size,_,_=struct.unpack_from('<IIII',blob,ptr)
                raw=rva_to_raw(rva);out[keys+(id,)]=pe[raw:raw+size]
        return out
    entries=walk(0,());images,group=read_ico(ico)
    assert entries[(14,1,1033)]==group
    assert len(entries)==len(images)+1
    for i,img in enumerate(images,1):assert entries[(3,i,1033)]==img
    print(f'PASS: {len(images)} icon resolutions and group resource verified in PE')

if __name__=='__main__':
    path,icon=map(Path,sys.argv[1:]);ico=icon.read_bytes()
    pe=embed(path.read_bytes(),ico);verify(pe,ico);path.write_bytes(pe)
