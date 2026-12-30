"""Generate package logos and widget picker images for Garmin Stats."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "GarminStats.Widget" / "Assets"
PROVIDER = ROOT / "src" / "GarminStats.Widget" / "ProviderAssets"

TEAL = (0, 124, 195, 255)
DARK = (18, 24, 32, 255)
CARD = (28, 38, 50, 255)
WHITE = (245, 248, 250, 255)
MUTED = (168, 180, 194, 255)
ACCENT = (80, 200, 160, 255)


def font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for name in (
        "C:/Windows/Fonts/segoeui.ttf",
        "C:/Windows/Fonts/arial.ttf",
    ):
        path = Path(name)
        if path.exists():
            return ImageFont.truetype(str(path), size)
    return ImageFont.load_default()


def rounded_rect(draw: ImageDraw.ImageDraw, box, radius: int, fill) -> None:
    draw.rounded_rectangle(box, radius=radius, fill=fill)


def logo(size: int) -> Image.Image:
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    pad = max(1, size // 16)
    rounded_rect(draw, (pad, pad, size - pad - 1, size - pad - 1), size // 5, TEAL)
    # Simple pulse / activity mark
    mid = size // 2
    stroke = max(2, size // 14)
    points = [
        (size * 0.18, mid),
        (size * 0.34, mid),
        (size * 0.42, size * 0.32),
        (size * 0.52, size * 0.70),
        (size * 0.62, mid),
        (size * 0.82, mid),
    ]
    draw.line(points, fill=WHITE, width=stroke, joint="curve")
    return image


def save_logo(path: Path, size: int) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    logo(size).save(path, "PNG")


def screenshot(width: int, height: int, compact: bool) -> Image.Image:
    image = Image.new("RGBA", (width, height), DARK)
    draw = ImageDraw.Draw(image)
    rounded_rect(draw, (8, 8, width - 9, height - 9), 16, CARD)
    title = font(18 if compact else 20)
    body = font(14 if compact else 16)
    small = font(12 if compact else 13)
    draw.text((24, 20), "Garmin Stats", font=title, fill=WHITE)
    draw.text((24, 48), "Strength  ·  Dec 28, 6:11 AM", font=body, fill=ACCENT)
    draw.text((24, 72), "36:44    Avg 105    Max 148    342 cal", font=small, fill=WHITE)
    if not compact:
        draw.text((24, 108), "Steps  8,432 / 10,000", font=body, fill=WHITE)
        draw.text((24, 134), "Resting HR  52 bpm", font=body, fill=WHITE)
        draw.text((24, 160), "Sleep 82    Body Battery 67", font=small, fill=MUTED)
        draw.text((24, height - 36), "Refresh", font=small, fill=TEAL)
    else:
        draw.text((24, 100), "8,432 steps   ·   RHR 52", font=small, fill=MUTED)
    return image


def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    PROVIDER.mkdir(parents=True, exist_ok=True)

    save_logo(ASSETS / "StoreLogo.png", 50)
    save_logo(ASSETS / "Square44x44Logo.png", 44)
    save_logo(ASSETS / "Square44x44Logo.scale-200.png", 88)
    save_logo(ASSETS / "Square150x150Logo.png", 150)
    save_logo(ASSETS / "Square150x150Logo.scale-200.png", 300)
    save_logo(ASSETS / "LockScreenLogo.scale-200.png", 48)
    save_logo(PROVIDER / "Garmin_Icon.png", 64)

    splash = Image.new("RGBA", (620, 300), DARK)
    mark = logo(96)
    splash.paste(mark, ((620 - 96) // 2, 70), mark)
    draw = ImageDraw.Draw(splash)
    draw.text((210, 190), "Garmin Stats", font=font(28), fill=WHITE)
    splash.save(ASSETS / "SplashScreen.png", "PNG")
    splash.resize((1240, 600)).save(ASSETS / "SplashScreen.scale-200.png", "PNG")

    wide = Image.new("RGBA", (310, 150), DARK)
    mark = logo(56)
    wide.paste(mark, (18, 47), mark)
    ImageDraw.Draw(wide).text((90, 58), "Garmin Stats", font=font(22), fill=WHITE)
    wide.save(ASSETS / "Wide310x150Logo.png", "PNG")
    wide.resize((620, 300)).save(ASSETS / "Wide310x150Logo.scale-200.png", "PNG")

    screenshot(300, 150, compact=True).save(PROVIDER / "Garmin_Screenshot_Small.png", "PNG")
    screenshot(300, 304, compact=False).save(PROVIDER / "Garmin_Screenshot.png", "PNG")
    screenshot(300, 304, compact=False).save(PROVIDER / "Garmin_Screenshot_Medium.png", "PNG")
    print(f"Wrote assets under {ASSETS} and {PROVIDER}")


if __name__ == "__main__":
    main()
