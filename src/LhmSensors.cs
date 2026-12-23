using LibreHardwareMonitor.Hardware;

namespace RedCore;

public sealed record SensorReading(string Category, string Hardware, string Name, float Value, string Kind);

/// <summary>
/// Sensores via LibreHardwareMonitor (CPU, GPU e placa-mãe).
/// CPU/placa-mãe exigem admin (driver); a GPU costuma funcionar sem.
/// </summary>
public sealed class LhmSensors : IDisposable
{
    private readonly Computer _computer;
    private bool _opened;

    public LhmSensors()
    {
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
        };
        try
        {
            _computer.Open();
            _opened = true;
        }
        catch
        {
            // sem admin ou driver indisponível: segue sem sensores
        }
    }

    public List<SensorReading> Sample()
    {
        var list = new List<SensorReading>();
        if (!_opened) return list;
        try
        {
            foreach (var hw in _computer.Hardware)
                Collect(hw, list);
        }
        catch { }
        return list;
    }

    private static void Collect(IHardware hw, List<SensorReading> list)
    {
        try { hw.Update(); } catch { }
        var category = hw.HardwareType switch
        {
            HardwareType.Cpu => "CPU",
            HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel => "GPU",
            HardwareType.Motherboard => "Placa-mãe",
            HardwareType.SuperIO => "Placa-mãe",
            _ => hw.HardwareType.ToString(),
        };
        foreach (var s in hw.Sensors)
        {
            if (s.Value is not float v) continue;
            switch (s.SensorType)
            {
                case SensorType.Temperature when v > 0:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "temp"));
                    break;
                case SensorType.Fan:
                    // RPM 0 e leitura valida (ventoinha parada/fisicamente interrompida):
                    // manter o sensor para a interface mostrar a ventoinha parada.
                    // Sensor ausente/sem valor (null, acima) continua fora da lista.
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "fan"));
                    break;
                case SensorType.Control:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "pwm"));
                    break;
                case SensorType.Load:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "load"));
                    break;
                case SensorType.Clock:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "clock"));
                    break;
                case SensorType.Power:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "power"));
                    break;
                case SensorType.Voltage when v > 0:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "voltage"));
                    break;
                case SensorType.SmallData:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "smalldata"));
                    break;
                case SensorType.Data:
                    list.Add(new SensorReading(category, hw.Name, s.Name, v, "data"));
                    break;
            }
        }
        foreach (var sub in hw.SubHardware)
            Collect(sub, list);
    }

    public void Dispose()
    {
        try { _computer.Close(); } catch { }
    }
}
