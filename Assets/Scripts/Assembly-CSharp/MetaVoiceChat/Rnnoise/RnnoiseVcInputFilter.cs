using MetaVoiceChat.Input;

namespace MetaVoiceChat.Rnnoise
{
	public class RnnoiseVcInputFilter : VcInputFilter
	{
		public MetaVc metaVc;

		protected override void Filter(int index, ref float[] samples)
		{
		}
	}
}
