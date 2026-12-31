// Written by scripts/python-easy.mjs from the command catalogue: do not edit (node scripts/python-easy.mjs).

export interface EasyCreator { positional: string[]; required: number; keywords: string[] }

export const EASY_CREATORS: Record<string, EasyCreator> = {
  "wall": {
    "positional": [
      "start",
      "end",
      "h"
    ],
    "required": 2,
    "keywords": [
      "storey",
      "type",
      "join",
      "join_style",
      "no_type",
      "thickness",
      "material",
      "reference",
      "remember_reference",
      "top",
      "flip",
      "lean",
      "lean_from",
      "opening_cut",
      "thickness_top",
      "plumb_face",
      "taper_layer",
      "x3",
      "y3",
      "base",
      "height",
      "base_offset",
      "top_offset"
    ]
  },
  "slab": {
    "positional": [
      "points",
      "t"
    ],
    "required": 1,
    "keywords": [
      "storey",
      "type",
      "arcs",
      "offset",
      "no_type",
      "thickness",
      "material"
    ]
  },
  "column": {
    "positional": [
      "at",
      "h"
    ],
    "required": 1,
    "keywords": [
      "storey",
      "type",
      "section",
      "rotation",
      "top_offset",
      "height",
      "lean",
      "lean_toward",
      "top_x",
      "top_y",
      "base_cut",
      "top_cut",
      "base",
      "base_offset"
    ]
  },
  "beam": {
    "positional": [
      "start",
      "end"
    ],
    "required": 2,
    "keywords": [
      "storey",
      "type",
      "view_id",
      "a",
      "b",
      "z1",
      "z2",
      "insertion",
      "start_cut",
      "end_cut",
      "under",
      "under_offset",
      "join_style",
      "x3",
      "y3",
      "top",
      "top_end",
      "top_offset",
      "top_offset_end"
    ]
  },
  "door": {
    "positional": [
      "wall",
      "at"
    ],
    "required": 1,
    "keywords": [
      "type",
      "x",
      "y",
      "sill_from",
      "sill",
      "width",
      "height",
      "flip_hand",
      "flip_side"
    ]
  },
  "window": {
    "positional": [
      "wall",
      "at"
    ],
    "required": 1,
    "keywords": [
      "type",
      "x",
      "y",
      "sill_from",
      "sill",
      "width",
      "height",
      "flip_hand",
      "flip_side"
    ]
  },
  "room": {
    "positional": [
      "points"
    ],
    "required": 1,
    "keywords": [
      "storey",
      "region",
      "number",
      "height",
      "name",
      "function",
      "department",
      "finish_floor",
      "arcs"
    ]
  }
};
