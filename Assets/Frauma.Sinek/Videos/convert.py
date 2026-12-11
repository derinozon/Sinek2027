import cv2
import json

# Load the video
video_path = "Mickey.mp4"
cap = cv2.VideoCapture(video_path)

# Store average colors
frame_colors = []

while cap.isOpened():
    ret, frame = cap.read()
    if not ret:
        break
    
    # Compute the average color
    avg_color = frame.mean(axis=0).mean(axis=0)
    frame_colors.append({
        "r": int(avg_color[2]),  # OpenCV gives BGR, convert to RGB
        "g": int(avg_color[1]),
        "b": int(avg_color[0])
    })

# Release video capture
cap.release()

# Save the result to a JSON file
with open("average_colors.json", "w") as f:
    json.dump(frame_colors, f)
