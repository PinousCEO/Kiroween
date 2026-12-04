"""Pack the original skin, cloth and eye photographs for the Black Gate material."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageOps

root = Path(__file__).resolve().parents[1]
source = root / 'Art/src/interview_man'
body = source / 'rocketbox/Textures'
face = source / 'infinite'
out = root / 'BlackGate/Assets/BlackGate/Art/Characters'


def colour(path, name):
    Image.open(path).convert('RGB').save(out / (name + '_base.png'))


def normal(path, name, directx=False):
    data = np.array(Image.open(path).convert('RGB'))
    if directx:
        data[:, :, 1] = 255 - data[:, :, 1]
    Image.fromarray(data).save(out / (name + '_normal.png'))


def roughness(path, name, dry, range_):
    # Source values describe specular reflectance. The game reads roughness from G.
    spec = np.asarray(ImageOps.grayscale(Image.open(path)), dtype=np.float32)/255
    packed = np.zeros((*spec.shape, 3), dtype=np.uint8)
    packed[:, :, 0] = 255
    packed[:, :, 1] = np.clip(255*(dry-range_*spec), 0, 255).astype(np.uint8)
    Image.fromarray(packed).save(out / (name + '_rough.png'))


def eyes(path):
    original = Image.open(path).convert('RGB').crop((408, 1776, 672, 2040))
    rgb = np.asarray(original, dtype=np.float32)
    y, x = np.indices(rgb.shape[:2])
    radius = np.hypot(x-132, y-132)
    # Replace the two photographed studio lights with iris fibres sampled at
    # the same pupil radius. The in-game corneal highlight follows the lamp.
    mask = np.zeros(radius.shape)
    for cx, cy, rx, ry in [(114, 125, 13, 14), (148, 130, 11, 11), (105, 140, 6, 7)]:
        distance = np.hypot((x-cx)/rx, (y-cy)/ry)
        mask = np.maximum(mask, np.clip((1.2-distance)*4, 0, 1))
    theta = 1.45 + .52*np.sin(2*np.arctan2(y-132, x-132) + .4)
    sx = np.clip(np.rint(132+radius*np.cos(theta)).astype(int), 0, 263)
    sy = np.clip(np.rint(132+radius*np.sin(theta)).astype(int), 0, 263)
    mask *= np.clip((35-radius)/3, 0, 1) * np.clip((rgb.min(2)-30)/34, 0, 1)
    cleaned = rgb + mask[:, :, None]*(rgb[sy, sx]-rgb)
    Image.fromarray(cleaned.astype(np.uint8)).save(out/'InterviewerEyes_base.png')


if __name__ == '__main__':
    colour(body/'m013_body_color.tga', 'InterviewerBody')
    normal(body/'m013_body_normal.tga', 'InterviewerBody', directx=True)
    roughness(body/'m013_body_specular.tga', 'InterviewerBody', .91, .46)
    colour(face/'Map-COL.jpg', 'InterviewerFace')
    normal(face/'Infinite-Level_02_Tangent_SmoothUV.jpg', 'InterviewerFace')
    roughness(face/'Map-SPEC.jpg', 'InterviewerFace', .76, .38)
    eyes(body/'m013_head_color.tga')
