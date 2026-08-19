# Unity Inspector Configuration

- Treat scene, prefab, and ScriptableObject Inspector values as the source of truth for tunable behavior and component configuration.
- Whenever a serialized field is added, renamed, or removed in a script, update every scene, prefab, and asset containing that component in the same change.
- Assign required object references in the Inspector. Runtime lookup or component creation may only be a clearly documented fallback for genuinely runtime-created objects.
- Do not overwrite Rigidbody, Collider, Animator, AudioSource, camera, particle, or other component Inspector configuration unless an Inspector-exposed option explicitly authorizes that runtime behavior.
- Keep mutable gameplay state separate from serialized starting values so Play Mode progression does not alter or obscure the configured Inspector value.
- After changes, verify there are no unused serialized fields, missing required references, stale serialized properties, compiler errors, or compiler warnings.
- Compile both `Assembly-CSharp.csproj` and `Assembly-CSharp-Editor.csproj`; a runtime-only build is not sufficient because Editor tests may depend on public runtime APIs.
