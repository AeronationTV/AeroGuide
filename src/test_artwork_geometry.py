"""Portable model checks for the v5 artwork-path and projected case geometry.
These validate the math and expected fixtures, not Windows graphics or live HTTP.
Run with Python 3; the native launcher has its own Win32 test-double harness.
"""
import math,re
def asset_path(format_,file,id):
    if not file or '${FILENAME}' not in format_:
        return ''
    path=format_.replace('${FILENAME}',file).lstrip('/')
    if path.startswith('store_item_assets/'):
        path=path[len('store_item_assets/'):]
    return path if len(path)<400 and re.fullmatch(r'steam/apps/'+re.escape(id)+r'/(?:[a-zA-Z0-9_-]+/)*[a-zA-Z0-9_.-]+\.(?:jpg|jpeg|png)',path,re.I) else ''
id='3768760';fmt='steam/apps/'+id+'/${FILENAME}'
assert asset_path(fmt,'1159a696d257cbeb3f4479be3466cfba2ae938a0/library_600x900_2x.jpg',id)==id.join(['steam/apps/','/1159a696d257cbeb3f4479be3466cfba2ae938a0/library_600x900_2x.jpg'])
assert asset_path(fmt,'library_600x900.jpg',id)=='steam/apps/'+id+'/library_600x900.jpg'
assert asset_path('store_item_assets/'+fmt,'library_600x900.jpg',id)
for bad in ['../header.jpg','../../other.jpg','http://evil.example/a.jpg','%2E%2E/header.jpg','/header.jpg','poster.exe','file.jpg?bad=1']:
    assert not asset_path(fmt,bad,id),bad
assert not asset_path('steam/apps/123/${FILENAME}','library_600x900.jpg',id)
for i in range(-275,276):
    d=i/100; a=abs(d); f=max(.58,1-.155*a)
    w,h,depth=82*f,118*f,12.5*f
    cx,cy=1066+d*61,157.5+a*6
    yaw=-.25-(0 if d==0 else math.copysign(min(.92,a*.66),d))
    pitch=-.15-a*.018
    def p(x,y,z):
        rx=x*math.cos(yaw)+z*math.sin(yaw)
        rz=-x*math.sin(yaw)+z*math.cos(yaw)
        return cx+rx,cy+y*math.cos(pitch)-rz*math.sin(pitch)
    tl,tr,bl=p(-w/2,-h/2,depth/2),p(w/2,-h/2,depth/2),p(-w/2,h/2,depth/2)
    btl=p(-w/2,-h/2,-depth/2)
    area=abs((tr[0]-tl[0])*(bl[1]-tl[1])-(tr[1]-tl[1])*(bl[0]-tl[0]))
    assert area>400, (d,area)
    assert all(math.isfinite(v) for pt in (tl,tr,bl,btl) for v in pt)
    if d==0:
        assert 97<tl[1]<219 and 97<bl[1]<219 and 915<tl[0]<1217 and 915<tr[0]<1217
        assert abs(tl[0]-btl[0])>2, 'center case must show a physical spine'
    for aspect in (.5,2/3,1,460/215,16/9):
        u0,u1,v0,v1=.045,.955,.036,.964
        available=w*(u1-u0)/(h*(v1-v0))
        if aspect>available:
            span=(u1-u0)*w/aspect/h; v0=.5-span/2;v1=.5+span/2
        else:
            span=(v1-v0)*h*aspect/w; u0=.5-span/2;u1=.5+span/2
        assert 0<u0<u1<1 and 0<v0<v1<1
        assert abs(w*(u1-u0)/(h*(v1-v0))-aspect)<1e-8
print('PASS: versioned/legacy Steam paths, traversal rejection, 551 case projections and intact art fitting')

# Render beyond the old 2.75-slot cutoff. A 3.6-slot endpoint must be
# completely outside the rail, including its shadow, in both layouts.
for center,spacing,scale,left,right in [(1066,61,1,915,1217),(400,108,1.32,65,735)]:
    for d in (-3.6,3.6):
        factor=max(.58,1-.155*abs(d))
        yaw=-.25-math.copysign(min(.92,abs(d)*.66),d)
        radius=(82*factor*scale/2*abs(math.cos(yaw))+
                12.5*factor*scale/2*abs(math.sin(yaw)))+5
        x=center+d*spacing
        assert x+radius<left if d<0 else x-radius>right
print('PASS: covers slide entirely beyond both shelf edges before culling')
