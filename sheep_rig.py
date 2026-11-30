import bpy, math
from mathutils import Vector
obj = bpy.data.objects.get('geometry_0')
assert obj and obj.type == 'MESH'
bpy.ops.object.select_all(action='DESELECT')
bb = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
mn = [min(v[i] for v in bb) for i in range(3)]
mx = [max(v[i] for v in bb) for i in range(3)]
dx, dy, dz = [mx[i] - mn[i] for i in range(3)]
cx, cy = (mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2
arm = bpy.data.armatures.new('SheepWalk_Rig')
rig = bpy.data.objects.new('Sheep_Rig', arm)
bpy.context.collection.objects.link(rig)
rig.show_in_front = True
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
root = arm.edit_bones.new('Body')
root.head = (cx, cy, mn[2] + dz * .46)
root.tail = (cx, cy, mn[2] + dz * .72)
for name, yy in [('Front', cy + dy * .28), ('Back', cy - dy * .28)]:
    for side, xx in [('L', cx - dx * .27), ('R', cx + dx * .27)]:
        b = arm.edit_bones.new('Leg_' + name + '.' + side)
        b.head = (xx, yy, mn[2] + dz * .43)
        b.tail = (xx, yy, mn[2] + dz * .045)
        b.parent = root
bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT')
obj.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
scene = bpy.context.scene
scene.frame_start = 1; scene.frame_end = 16; scene.render.fps = 24
for p in rig.pose.bones:
    p.rotation_mode = 'XYZ'
    for f in (1, 5, 9, 13, 17):
        phase = {1: 0, 5: 1, 9: 0, 13: -1, 17: 0}[f]
        if p.name.startswith('Leg_Front'): phase *= 1 if p.name.endswith('.L') else -1
        elif p.name.startswith('Leg_Back'): phase *= -1 if p.name.endswith('.L') else 1
        p.rotation_euler[0] = math.radians(24) * phase
        p.keyframe_insert(data_path='rotation_euler', frame=f, group=p.name)
for fc in rig.animation_data.action.fcurves: fc.modifiers.new('CYCLES')
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=r'D:\Projects\Colourfur\Sheep_Walk.blend')
print('RIG_OK', len(arm.bones))
