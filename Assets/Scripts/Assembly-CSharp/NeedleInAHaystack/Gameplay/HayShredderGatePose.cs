namespace NeedleInAHaystack.Gameplay
{
	public readonly struct HayShredderGatePose
	{
		public float Dip { get; }

		public float Compression { get; }

		internal HayShredderGatePose(float dip, float compression)
		{
			Dip = dip;
			Compression = compression;
		}
	}
}
