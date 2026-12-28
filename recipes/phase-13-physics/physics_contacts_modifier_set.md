---
name: physics_contacts_modifier_set
old_tool: physics_contacts_modifier_set
request_type: physicsContactsModifierSet
description: "How to change contacts during the simulation (Physics.ContactModifyEvent)."
category: phase-13-physics
tags: [physics, contact, modify, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Physics.ContactModifyEvent (and ContactModifyEventCCD) lets a script change contacts while PhysX simulates;
set Collider.hasModifiableContacts = true on the colliders. Runtime code: it does not run in VRChat worlds.
```
