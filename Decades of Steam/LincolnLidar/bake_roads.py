# Run with the 4097 by 4097 north-first elevation grid (metres) and the three trace files.
import numpy as np, gzip,base64,struct,sys
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter1d,map_coordinates
from scipy.sparse.csgraph import connected_components,dijkstra
from scipy.sparse import coo_matrix
h=np.load(sys.argv[1])
lines=[]
for l in open('LincolnStreets.txt'):
 if l.startswith('#'): continue
 a=np.array(l.split(),float)
 lines.append((a[0],(a[1:].reshape(-1,2)-1200)*[2.01168,-2.01168]))
m=np.loadtxt("CanwickHill.csv",delimiter=',')[:,[0,2]]
lines.extend([(6,m[:1134]),(5.5,m[1134:]),(5.5,np.loadtxt("CanwickRoute.csv",delimiter=',')[:,[0,2]])])
samples=[]; lengths=[]
for width,p in lines:
 d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]
 q=np.array([np.interp(np.linspace(0,d[-1],int(d[-1])+1),d,v) for v in p.T]).T
 smooth=gaussian_filter1d(q,6,axis=0)
 q+=np.minimum(1,np.minimum(np.arange(len(q)),np.arange(len(q))[::-1])/16)[:,None]*(smooth-q)
 lengths.append(np.linalg.norm(np.diff(q,axis=0),axis=1).sum())
 samples.append(q[np.rint(np.linspace(0,len(q)-1,int(np.ceil(d[-1]/4))+1)).astype(int)])
p=np.vstack(samples)
T=cKDTree(p)
# Cap steep modern artefacts with symmetric upper/lower grade envelopes.
graph=T.sparse_distance_matrix(T,6.2,output_type='coo_matrix')
print('groups',connected_components(graph)[0], 'length',sum(lengths))
z=map_coordinates(h,[2048-p[:,1]/1.17871875,2048+p[:,0]/1.17871875],order=1)
def envelope(height):
 n=len(p);g=coo_matrix((np.r_[graph.data*.14,height],(np.r_[graph.row,np.full(n,n)],np.r_[graph.col,np.arange(n)])),shape=(n+1,n+1))
 return dijkstra(g,indices=n)[:-1]
z=(envelope(z)+100-envelope(100-z))*.5
# Smooth along connected segments, including joins.
w=T.sparse_distance_matrix(T,25,output_type='coo_matrix')
w.data=np.exp(-.5*(w.data/8)**2)
for _ in range(2):z=(w@z)/(w@np.ones(len(z)))
z=(envelope(z)+100-envelope(100-z))*.5
raw=bytearray();offset=0;peak=0
for (width,_),q in zip(lines,samples):
 v=z[offset:offset+len(q)]
 peak=max(peak,max(abs(np.diff(v))/np.linalg.norm(np.diff(q,axis=0),axis=1)))
 raw+=struct.pack('<HH',int(round(width*100)),len(q))
 r=np.rint(np.c_[q,v]*100).astype('<i4')
 raw+=r[0].tobytes()
 delta=np.diff(r,axis=0)
 assert abs(delta).max()<32768
 raw+=delta.astype('<i2').tobytes()
 offset+=len(q)
print('peak longitudinal gradient',peak,'points',offset)
open('LincolnProfiles.txt','w').write(base64.encodebytes(gzip.compress(raw,mtime=0)).decode())
