"""앱 아이콘 · 스토어 그림 생성 — 색 바퀴(가운데 빈칸 + 빨강 · 주황 · 노랑 · 초록 · 파랑 · 보라 육각 여섯, 2026-11-30 사용자 선택 B안)

python AgentScripts/Build/AppIcon.py
  → Assets/Art/Icon/            APK 아이콘(Adaptive 전경 · 배경 432px — Unity 6.6의 Android 아이콘은 Adaptive뿐) — 뒤에 Setup/Phase9AndroidIcon.cs
  → Builds/Store/icon_512.png   원스토어 대표 아이콘(모서리 직각 · 그림은 가운데 396px 안 · 투명 없음 — Docs/StoreListing.md)
  → Builds/Store/graphic_1024x578.png  원스토어 그래픽 이미지
"""
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ASSETS = os.path.join(ROOT, "Assets", "Art", "Icon")
STORE = os.path.join(ROOT, "Builds", "Store")
FONT = os.path.join(ROOT, "Assets", "Art", "Fonts", "Dongle-Bold.ttf")

PAPER, INK, CELL, MUTED = "#F1EBDC", "#38220D", "#FFFDF7", "#8A7460"
RED, YELLOW, BLUE = "#D8402E", "#F1B926", "#2E69CF"
ORANGE, GREEN, PURPLE = "#EE7E26", "#2A9D56", "#8A47B3"

SS = 4          # 4배로 그려 줄인다
R3 = math.sqrt(3)
RING = [(R3 / 2, -1.5, RED), (R3, 0, ORANGE), (R3 / 2, 1.5, YELLOW), (-R3 / 2, 1.5, GREEN), (-R3, 0, BLUE), (-R3 / 2, -1.5, PURPLE), (0, 0, CELL)]


def hexagon(draw, cx, cy, radius, fill):
    draw.polygon([(cx + radius * math.cos(math.radians(60 * i - 90)), cy + radius * math.sin(math.radians(60 * i - 90))) for i in range(6)], fill=fill)


def wheel(image, cx, cy, d):
    """image(4배 크기) 위 (cx, cy)에 칸 반지름 d의 색 바퀴 — 어두운 육각을 먼저 깔고 색 육각을 얹어 테두리를 만든다. 바퀴 반지름은 약 2.71d"""
    draw = ImageDraw.Draw(image)
    edge = d * 5 / 74
    for dx, dy, _ in RING:
        hexagon(draw, (cx + dx * d) * SS, (cy + dy * d) * SS, (d + edge) * SS, INK)
    for dx, dy, color in RING:
        hexagon(draw, (cx + dx * d) * SS, (cy + dy * d) * SS, (d - edge) * SS, color)


def canvas(width, height, color):
    return Image.new("RGBA", (width * SS, height * SS), color)


def finish(image):
    return image.resize((image.width // SS, image.height // SS), Image.LANCZOS)


def save(image, folder, name):
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, name)
    image.save(path, optimize=True)
    print(f"{os.path.relpath(path, ROOT)}  {image.size[0]}x{image.size[1]} {image.mode}  {os.path.getsize(path):,} bytes")


# APK — Adaptive: 108dp 중 가운데 지름 66dp(432px 중 264px) 원 안만 어느 런처에서도 보인다 → 바퀴 반지름 125px
foreground = canvas(432, 432, (0, 0, 0, 0))
wheel(foreground, 216, 216, 46)
save(finish(foreground), ASSETS, "AppIconForeground.png")
save(Image.new("RGB", (432, 432), PAPER), ASSETS, "AppIconBackground.png")

# 스토어 대표 아이콘 — 바퀴 393 × 380px
icon = canvas(512, 512, PAPER)
wheel(icon, 256, 256, 74)
save(finish(icon).convert("RGB"), STORE, "icon_512.png")

# 스토어 그래픽 이미지 — 왼쪽 바퀴, 오른쪽 타이틀 글자(타이틀 화면과 같은 색 차례) · 부제
graphic = canvas(1024, 578, PAPER)
wheel(graphic, 262, 289, 70)
graphic = finish(graphic).convert("RGB")
draw = ImageDraw.Draw(graphic)
title_font = ImageFont.truetype(FONT, 230)
x = 500
for letter, color in zip("컬러링붓", [RED, YELLOW, BLUE, GREEN]):
    draw.text((x, 275), letter, font=title_font, fill=color, stroke_width=11, stroke_fill=INK, anchor="ls")
    x += draw.textlength(letter, font=title_font) + 4
draw.text(((500 + x) / 2, 432), "붓으로 칠하는 육각 퍼즐", font=ImageFont.truetype(FONT, 78), fill=MUTED, anchor="ms")
save(graphic, STORE, "graphic_1024x578.png")
