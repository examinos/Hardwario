using FT260.Reports;

namespace FT260;

public sealed partial class Ft260
{
    private const int MaxWritePayload = Tf260Reports.MaximumI2cDataLength;
}
