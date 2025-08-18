import socket
import cv2
import numpy as np
from ultralytics import YOLO
import struct
import json

model = YOLO("yolov8n.pt")

HOST = '127.0.0.1'
PORT = 9999

def recvall(sock, size):
    data = b""
    while len(data) < size:
        packet = sock.recv(size - len(data))
        if not packet:
            return None
        data += packet
    return data

server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
server.bind((HOST, PORT))
server.listen(1)
print("YOLO server waiting for Unity connection...")

conn, addr = server.accept()
print("Connected by", addr)

try:
    while True:
        # Receive image length (4 bytes, big-endian)
        packed_msg_size = recvall(conn, 4)
        if not packed_msg_size:
            break
        msg_size = struct.unpack("!I", packed_msg_size)[0]

        # Receive image data
        frame_data = recvall(conn, msg_size)
        if not frame_data:
            break

        # Decode frame
        nparr = np.frombuffer(frame_data, np.uint8)
        frame = cv2.imdecode(nparr, cv2.IMREAD_COLOR)
        if frame is None:
            print("Failed to decode frame.")
            continue

        results = model(frame)[0]
        hostiles = []

        for box in results.boxes:
            cls_id = int(box.cls[0])
            label = model.names[cls_id]
            if label != "person":
                continue
            x1, y1, x2, y2 = map(int, box.xyxy[0])
            conf = float(box.conf[0])
            hostiles.append({
                "x1": x1,
                "y1": y1,
                "x2": x2,
                "y2": y2,
                "conf": conf
            })

        # Send hostile data back as JSON
        response = json.dumps(hostiles).encode()
        conn.sendall(struct.pack("!I", len(response)) + response)
except Exception as e:
    print("Error:", e)
finally:
    conn.close()
    server.close()
    print("Server closed.")