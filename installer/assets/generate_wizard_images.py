"""生成 Inno Setup 左侧向导图，不依赖外部设计素材。

用法：python installer/assets/generate_wizard_images.py
输出：wizard-large.png（164×314）、wizard-small.png（55×55）
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "installer" / "assets"
ICON = ROOT / "src" / "GitDesk.Windows" / "Assets" / "app-icon.png"
FONT_SEMI = Path(r"C:\Windows\Fonts\seguisb.ttf")
FONT_REG = Path(r"C:\Windows\Fonts\segoeui.ttf")


def rounded_mask(size, radius):
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius=radius, fill=255)
    return mask


def vertical_gradient(size, top, bottom):
    img = Image.new("RGBA", size)
    draw = ImageDraw.Draw(img)
    for y in range(size[1]):
        t = y / max(1, size[1] - 1)
        color = tuple(round(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        draw.line((0, y, size[0], y), fill=color)
    return img


def make_large(scale=4):
    w, h = 164 * scale, 314 * scale
    img = vertical_gradient((w, h), (11, 18, 32), (17, 28, 46))

    # 右上角蓝色光晕，避免整块死黑
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((-w * 0.35, -h * 0.15, w * 0.9, h * 0.55), fill=(49, 130, 246, 55))
    glow = glow.filter(ImageFilter.GaussianBlur(70 * scale // 4))
    img.alpha_composite(glow)

    # 光晕已经提供层次，留白即可，不再叠加线条


    # 图标底座
    card = Image.new("RGBA", (104 * scale, 104 * scale), (0, 0, 0, 0))
    cd = ImageDraw.Draw(card)
    cd.rounded_rectangle((0, 0, card.width - 1, card.height - 1), radius=18 * scale,
                         fill=(22, 32, 49, 255), outline=(48, 68, 98, 255), width=scale)
    card.putalpha(rounded_mask(card.size, 18 * scale))
    img.alpha_composite(card, ((w - card.width) // 2, 40 * scale))

    icon = Image.open(ICON).convert("RGBA")
    icon = icon.resize((82 * scale, 82 * scale), Image.LANCZOS)
    img.alpha_composite(icon, ((w - icon.width) // 2, 51 * scale))

    draw = ImageDraw.Draw(img)
    title_font = ImageFont.truetype(str(FONT_SEMI), 25 * scale)
    tag_font = ImageFont.truetype(str(FONT_REG), 6.8 * scale)
    foot_font = ImageFont.truetype(str(FONT_REG), 6.4 * scale)

    title = "GitDesk"
    tw = draw.textlength(title, font=title_font)
    draw.text(((w - tw) / 2, 154 * scale), title, font=title_font, fill=(246, 250, 255, 255))

    tag = "WINDOWS GIT CLIENT"
    tw = draw.textlength(tag, font=tag_font)
    draw.text(((w - tw) / 2, 188 * scale), tag, font=tag_font, fill=(142, 176, 214, 255))

    draw.rounded_rectangle((w / 2 - 21 * scale, 206 * scale, w / 2 + 21 * scale, 208.3 * scale),
                           radius=scale, fill=(61, 139, 253, 255))

    foot = "styisme / GitHub"
    tw = draw.textlength(foot, font=foot_font)
    draw.text(((w - tw) / 2, 290 * scale), foot, font=foot_font, fill=(104, 128, 160, 255))

    return img.resize((164, 314), Image.LANCZOS)


def make_small(scale=8):
    size = 55 * scale
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((0, 0, size - 1, size - 1), radius=10 * scale,
                        fill=(18, 27, 43, 255), outline=(52, 74, 105, 255), width=scale)
    img.putalpha(rounded_mask(img.size, 10 * scale))
    icon = Image.open(ICON).convert("RGBA").resize((38 * scale, 38 * scale), Image.LANCZOS)
    img.alpha_composite(icon, ((size - icon.width) // 2, (size - icon.height) // 2))
    return img.resize((55, 55), Image.LANCZOS)


if __name__ == "__main__":
    ASSETS.mkdir(parents=True, exist_ok=True)
    make_large().save(ASSETS / "wizard-large.png", optimize=True)
    make_small().save(ASSETS / "wizard-small.png", optimize=True)
    print("generated", ASSETS / "wizard-large.png", ASSETS / "wizard-small.png")
