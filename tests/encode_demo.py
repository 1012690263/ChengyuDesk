"""Encode the test WebView recording at its measured presentation times."""
from pathlib import Path
from fractions import Fraction
import av

folder = Path(__file__).parent / 'out' / 'frames'
stamps = [int(t) for t in (folder / 'timings.txt').read_text(encoding='utf-8-sig').splitlines()]
dest = Path(__file__).parents[1] / '澄屿桌面-3.0-交互演示.mp4'
assert len(stamps) > 40, len(stamps)
with av.open(str(dest), 'w', options={'movflags': 'faststart'}) as video:
    stream = video.add_stream('libx264', rate=30)
    stream.options = {'crf': '18', 'preset': 'veryfast', 'threads':'4'}
    stream.width, stream.height = 1680, 1050
    stream.pix_fmt = 'yuv420p'
    stream.time_base = Fraction(1, 1000)
    stream.codec_context.time_base = Fraction(1, 1000)
    for ts in stamps:
        with av.open(str(folder / f'{ts}.jpg'), format='mjpeg') as src:
            pic = next(src.decode(video=0)).reformat(format='yuv420p')
            assert pic.width == stream.width and pic.height == stream.height, (pic.width, pic.height)
            pic.pict_type = 0
            pic.pts = ts
            pic.time_base = Fraction(1, 1000)
            for packet in stream.encode(pic):
                video.mux(packet)
    for packet in stream.encode():
        video.mux(packet)
with av.open(str(dest)) as video:
    count = sum(1 for _ in video.decode(video=0))
    print(count, video.duration, dest.stat().st_size)
    assert count == len(stamps) and 15000000 < video.duration < 19000000

