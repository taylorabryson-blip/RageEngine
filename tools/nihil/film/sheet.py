import numpy as np,cv2,sys
W,H=int(sys.argv[3]),int(sys.argv[4])
a=np.fromfile(sys.argv[1],np.uint8).reshape(-1,H,W,3)
if len(a)%2: a=np.concatenate([a,a[:1]*0])
cv2.imwrite(sys.argv[2],cv2.cvtColor(np.vstack([np.hstack(a[i:i+2]) for i in range(0,len(a),2)]),cv2.COLOR_RGB2BGR),[cv2.IMWRITE_JPEG_QUALITY,85]);print(len(a))
