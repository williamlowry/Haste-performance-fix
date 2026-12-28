using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace PerformanceIncrease
{
	/// <summary>
	/// ConfigMats.ProcessRenderer: a biome's own colours and values for some materials, put on top of
	/// every renderer that uses them. The game finds out which by comparing names, in capital letters,
	/// for each renderer again. That is fine for a missile, but a level has ten thousand renderers, and
	/// it left some 30 MB of text behind. What goes for a material doesn't change, so here it is looked up once.
	/// </summary>
	internal sealed class BiomeEdits
	{
		private struct Edit
		{
			public MaterialEdit.ValueType Kind;
			public int Name;
			public Color Color;
			public float Value;
			public Texture Texture;
		}

		private static readonly Edit[] None = new Edit[0];
		private static readonly ConditionalWeakTable<ConfigMats, BiomeEdits> All = new ConditionalWeakTable<ConfigMats, BiomeEdits>();
		private static readonly List<Material> Shared = new List<Material>();
		private static MaterialPropertyBlock _block;

		private readonly Dictionary<Material, Edit[]> _known = new Dictionary<Material, Edit[]>();

		public static void Apply(ConfigMats source, Renderer renderer)
		{
			BiomeEdits edits = All.GetOrCreateValue(source);
			renderer.GetSharedMaterials(Shared);
			bool changed = false;
			foreach (Material material in Shared)
			{
				Edit[] todo = edits.For(source, material);
				if (todo.Length == 0)
					continue;
				if (!changed)
				{
					changed = true;
					renderer.GetPropertyBlock(_block ??= new MaterialPropertyBlock());
				}
				foreach (Edit edit in todo)
				{
					switch (edit.Kind)
					{
						case MaterialEdit.ValueType.color:
							_block.SetColor(edit.Name, edit.Color);
							break;
						case MaterialEdit.ValueType.value:
							_block.SetFloat(edit.Name, edit.Value);
							break;
						case MaterialEdit.ValueType.Texture:
							_block.SetTexture(edit.Name, edit.Texture);
							break;
					}
				}
			}
			Shared.Clear();
			if (changed)
				renderer.SetPropertyBlock(_block);
		}

		private Edit[] For(ConfigMats source, Material material)
		{
			if (ReferenceEquals(material, null))
				return None;
			if (_known.TryGetValue(material, out Edit[] known))
				return known;
			// Things that make themselves a material of their own keep coming.
			if (_known.Count > 2000)
				_known.Clear();
			var found = new List<Edit>();
			if (material != null && material.shader.ToString().ToUpper().Contains(source.shaderNameTag.ToUpper()))
			{
				string name = material.name;
				foreach (MaterialTarget target in source.targets)
				{
					if (!target.enabled || !name.Contains(target.materialKey) && !source.ContainsKey(target.additionalKeys, name))
						continue;
					foreach (MaterialEdit edit in target.edits)
					{
						bool fits = edit.valueType == MaterialEdit.ValueType.color ? material.HasColor(edit.variableKey)
							: edit.valueType == MaterialEdit.ValueType.value ? material.HasFloat(edit.variableKey)
							: edit.valueType == MaterialEdit.ValueType.Texture && edit.texture != null && material.HasTexture(edit.variableKey);
						if (fits)
						{
							found.Add(new Edit
							{
								Kind = edit.valueType,
								Name = Shader.PropertyToID(edit.variableKey),
								Color = edit.color,
								Value = edit.value,
								Texture = edit.texture
							});
						}
					}
				}
			}
			return _known[material] = found.Count == 0 ? None : found.ToArray();
		}
	}
}
