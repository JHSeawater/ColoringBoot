"""앱 아이콘 · 스토어 그림 생성 — 색 바퀴(가운데 빈칸 + 빨강 · 주황 · 노랑 · 초록 · 파랑 · 보라 육각 여섯, 2026-11-30 사용자 선택 B안)

python AgentScripts/Build/AppIcon.py
  → Assets/Art/Icon/            APK 아이콘(Adaptive 전경 · 배경 432px — Unity 6.6의 Android 아이콘은 Adaptive뿐) — 뒤에 Setup/Phase9AndroidIcon.cs
  → Builds/Store/icon_512.png   원스토어 대표 아이콘(모서리 직각 · 그림은 가운데 396px 안 · 투명 없음 — Docs/StoreListing.md)
  → Builds/Store/graphic_1024x578.png  원스토어 그래픽 이미지
  → Builds/Store/AppsInToss/      앱인토스 로고 600 · 썸네일 1932 × 828(AppsInToss/src/의 게임 화면 캡처 합성) · 스크린샷 636 × 1048(원스토어 720 × 1280 스크린샷에 좌우 종이색 여백)
"""
import glob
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


# 앱인토스 — 로고 600 × 600(대표 아이콘과 같은 비율 — 바퀴가 가운데 원 안) · 미니앱 홈 썸네일 1932 × 828 · 세로 스크린샷 636 × 1048
AIT = os.path.join(STORE, "AppsInToss")
logo = canvas(600, 600, PAPER)
wheel(logo, 300, 300, 87)
save(finish(logo).convert("RGB"), AIT, "logo_600.png")

# 썸네일 — 실제 게임 화면 캡처(에디터 플레이 · Game 뷰 1080 × 1920을 2배로 찍은 2160 × 3840, src/)를 줄여 붙인다(늘리지 않음).
# 앱인토스 콘텐츠 제작 가이드: 플레이 화면을 보일 것 · 빈 공간을 색이나 블러로 채우지 말 것 · 글자는 로고나 짧은 문구만.
# 가운데 = 챕터 4 "11. 꽃" 세 수 뒤 넷째 획을 끄는 중(붓 · 안내선 · 빨강 + 파랑 = 보라)과 색 섞기 범례, 오른쪽 = 챕터 4 완성 그림, 왼쪽 = 작은 로고 · 제목
SRC = os.path.join(AIT, "src")
PAPER_RGB = (241, 235, 220)  # 게임 화면 바탕(캡처에서 잰 값) — 이어 붙인 자리가 보이지 않게
shot = Image.open(os.path.join(SRC, "flower3drag.png")).convert("RGB")
picture = Image.open(os.path.join(SRC, "ch4picture.png")).convert("RGB").crop((26, 280, 2138, 2798))  # 위의 제목 글자는 뺀다
board = shot.crop((234, 1444, 1926, 2568))
legend = shot.crop((200, 942, 1960, 1018))


def fit(image, height):
    return image.resize((round(image.width * height / image.height), height), Image.LANCZOS)


thumb = Image.new("RGB", (1932, 828), PAPER_RGB)
picture = fit(picture, 776)
thumb.paste(picture, (1932 - 30 - picture.width, 26))
scale = 560 / board.height
board = fit(board, 560)
legend = fit(legend, round(legend.height * scale * 0.85))  # 범례는 조금 작게 — 오른쪽 그림의 고리에 닿지 않게
middle = (380 + 1932 - 30 - picture.width) // 2
top = (828 - (legend.height + 44 + board.height)) // 2
thumb.paste(legend, (middle - legend.width // 2, top))
thumb.paste(board, (middle - board.width // 2, top + legend.height + 44))

logo = canvas(340, 828, PAPER_RGB)
wheel(logo, 190, 330, 50)
logo = finish(logo).convert("RGB")
draw = ImageDraw.Draw(logo)
title_font = ImageFont.truetype(FONT, 124)
width = sum(draw.textlength(letter, font=title_font) + 3 for letter in "컬러링붓") - 3
x = 190 - width / 2
for letter, color in zip("컬러링붓", [RED, YELLOW, BLUE, GREEN]):
    draw.text((x, 560), letter, font=title_font, fill=color, stroke_width=7, stroke_fill=INK, anchor="ls")
    x += draw.textlength(letter, font=title_font) + 3
thumb.paste(logo, (0, 0))
save(thumb, AIT, "thumbnail_1932x828.png")

# 스크린샷 — 720 × 1280을 높이 1048로 줄이고(590px 폭) 좌우를 화면 바탕과 같은 종이색으로 채운다
for path in sorted(glob.glob(os.path.join(STORE, "0*.png"))):
    shot = Image.open(path).convert("RGB")
    width = round(shot.width * 1048 / shot.height)
    page = Image.new("RGB", (636, 1048), PAPER)
    page.paste(shot.resize((width, 1048), Image.LANCZOS), ((636 - width) // 2, 0))
    save(page, AIT, os.path.basename(path))
