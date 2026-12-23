"""Soft distant ground shadows for the orthographic map camera, in terrain vertex alpha."""
import numpy as np
from math import radians, sin, cos, tan
from geometry import turn

PITCH, YAW = 50, 30
SLOPE = np.array([sin(radians(YAW)), cos(radians(YAW))]) / tan(radians(PITCH))
DENSITY = 4  # texels per metre, only used in the offline bake
CENTER = 96 * DENSITY
depth = np.full((2*CENTER, 2*CENTER), -100, dtype=np.float32)
samples = {}


def project(p):
    xy = p[:, :2] + p[:, 2, None] * SLOPE
    return np.rint(xy * DENSITY + CENTER).astype(int).T


def register(name, vertices, faces):
    # Subdivide large triangles only. Instances reuse the samples in local space.
    triangles = vertices[faces]
    points = [vertices]
    while len(triangles):
        large = np.ptp(triangles, axis=1).max(axis=1) > .28
        a, b, c = triangles[large].transpose(1, 0, 2)
        ab, bc, ca = (a+b)/2, (b+c)/2, (a+c)/2
        points.extend((ab, bc, ca))
        triangles = np.concatenate([np.stack(t, axis=1) for t in
                                    [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]])
    samples[name] = np.concatenate(points)


def cast(name, position, yaw, scale):
    p = (samples[name] * scale) @ turn(radians(yaw)).T + position
    x, y = project(p)
    np.maximum.at(depth, (y, x), p[:, 2])


def shade(p):
    x, y = project(p)
    total = np.zeros(len(x))
    for j in range(-2, 3):
        for i in range(-2, 3):
            weight = (3 - abs(i)) * (3 - abs(j))
            total += weight * (depth[y+j, x+i] > p[:, 2] + .14)
    return np.rint(255 * total / 81).astype(np.uint8)
