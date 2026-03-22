using System;
using System.Collections.Generic;
using System.Globalization;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;

namespace InkkSlinger;

internal static class PathMarkupParser
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(PathMarkupParser));

    public static PathGeometry Parse(string data)
    {
        Log.Debug("[PathMarkupParser] Parse entered with data length={DataLength}", data?.Length ?? 0);
        try
        {
            var parser = new Parser(data);
            var result = parser.Parse();
            Log.Information("[PathMarkupParser] Parse completed successfully with figureCount={FigureCount}", result.Figures.Count);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[PathMarkupParser] Parse failed with exception");
            throw;
        }
    }

    private sealed class Parser
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<Parser>();

        private readonly string _data;
        private int _index;
        private char _command;
        private readonly List<GeometryFigure> _figures = new();
        private readonly List<Vector2> _currentPoints = new();
        private Vector2 _current;
        private Vector2 _figureStart;
        private bool _hasOpenFigure;
        private Vector2? _lastCubicControl;
        private Vector2? _lastQuadraticControl;
        private char _lastCurveCommand;

        public Parser(string data)
        {
            Log.Debug("[PathMarkupParser] Parser constructor entered with data length={DataLength}", data?.Length ?? 0);
            _data = data;
            Log.Debug("[PathMarkupParser] Parser constructor completed");
        }

        public PathGeometry Parse()
        {
            Log.Debug("[Parser] Parse entered");
            var loopCount = 0;
            while (TryReadCommandOrContinue(out var command))
            {
                loopCount++;
                Log.Debug("[Parser] Parse loop iteration {LoopCount} with command={Command}", loopCount, command);
                _command = command;
                ExecuteCommand();
            }

            Log.Debug("[Parser] Parse loop completed after {LoopCount} iterations", loopCount);
            CloseOpenFigure(false);
            var geometry = new PathGeometry();
            Log.Debug("[Parser] Parse adding {FigureCount} figures to geometry", _figures.Count);
            geometry.Figures.AddRange(_figures);
            Log.Information("[Parser] Parse completed with figureCount={FigureCount}", geometry.Figures.Count);
            return geometry;
        }

        private bool TryReadCommandOrContinue(out char command)
        {
            Log.Debug("[Parser] TryReadCommandOrContinue entered at index={Index}, dataLength={DataLength}", _index, _data.Length);
            SkipSeparators();
            if (_index >= _data.Length)
            {
                Log.Debug("[Parser] TryReadCommandOrContinue early exit: index ({Index}) >= dataLength ({DataLength})", _index, _data.Length);
                command = default;
                return false;
            }

            var c = _data[_index];
            Log.Debug("[Parser] TryReadCommandOrContinue read char '{Char}' at index {Index}", c, _index);
            if (char.IsLetter(c))
            {
                _index++;
                command = c;
                Log.Debug("[Parser] TryReadCommandOrContinue returning letter command '{Command}'", command);
                return true;
            }

            if (_command == default)
            {
                Log.Warning("[Parser] TryReadCommandOrContinue throwing FormatException: no current command and non-letter char '{Char}'", c);
                throw new FormatException($"Path data is invalid near '{_data[_index..]}'.");
            }

            command = _command;
            Log.Debug("[Parser] TryReadCommandOrContinue returning repeated command '{Command}'", command);
            return true;
        }

        private void ExecuteCommand()
        {
            Log.Debug("[Parser] ExecuteCommand entered with command='{Command}'", _command);
            switch (_command)
            {
                case 'M':
                    Log.Debug("[Parser] ExecuteCommand dispatching MoveTo relative=false");
                    MoveTo(relative: false);
                    break;
                case 'm':
                    Log.Debug("[Parser] ExecuteCommand dispatching MoveTo relative=true");
                    MoveTo(relative: true);
                    break;
                case 'L':
                    Log.Debug("[Parser] ExecuteCommand dispatching LineTo relative=false");
                    LineTo(relative: false);
                    break;
                case 'l':
                    Log.Debug("[Parser] ExecuteCommand dispatching LineTo relative=true");
                    LineTo(relative: true);
                    break;
                case 'H':
                    Log.Debug("[Parser] ExecuteCommand dispatching HorizontalTo relative=false");
                    HorizontalTo(relative: false);
                    break;
                case 'h':
                    Log.Debug("[Parser] ExecuteCommand dispatching HorizontalTo relative=true");
                    HorizontalTo(relative: true);
                    break;
                case 'V':
                    Log.Debug("[Parser] ExecuteCommand dispatching VerticalTo relative=false");
                    VerticalTo(relative: false);
                    break;
                case 'v':
                    Log.Debug("[Parser] ExecuteCommand dispatching VerticalTo relative=true");
                    VerticalTo(relative: true);
                    break;
                case 'C':
                    Log.Debug("[Parser] ExecuteCommand dispatching CubicTo relative=false");
                    CubicTo(relative: false);
                    break;
                case 'c':
                    Log.Debug("[Parser] ExecuteCommand dispatching CubicTo relative=true");
                    CubicTo(relative: true);
                    break;
                case 'S':
                    Log.Debug("[Parser] ExecuteCommand dispatching SmoothCubicTo relative=false");
                    SmoothCubicTo(relative: false);
                    break;
                case 's':
                    Log.Debug("[Parser] ExecuteCommand dispatching SmoothCubicTo relative=true");
                    SmoothCubicTo(relative: true);
                    break;
                case 'Q':
                    Log.Debug("[Parser] ExecuteCommand dispatching QuadraticTo relative=false");
                    QuadraticTo(relative: false);
                    break;
                case 'q':
                    Log.Debug("[Parser] ExecuteCommand dispatching QuadraticTo relative=true");
                    QuadraticTo(relative: true);
                    break;
                case 'T':
                    Log.Debug("[Parser] ExecuteCommand dispatching SmoothQuadraticTo relative=false");
                    SmoothQuadraticTo(relative: false);
                    break;
                case 't':
                    Log.Debug("[Parser] ExecuteCommand dispatching SmoothQuadraticTo relative=true");
                    SmoothQuadraticTo(relative: true);
                    break;
                case 'A':
                    Log.Debug("[Parser] ExecuteCommand dispatching ArcTo relative=false");
                    ArcTo(relative: false);
                    break;
                case 'a':
                    Log.Debug("[Parser] ExecuteCommand dispatching ArcTo relative=true");
                    ArcTo(relative: true);
                    break;
                case 'Z':
                    Log.Debug("[Parser] ExecuteCommand dispatching CloseOpenFigure closed=true (Z)");
                    CloseOpenFigure(true);
                    ClearCurveState();
                    break;
                case 'z':
                    Log.Debug("[Parser] ExecuteCommand dispatching CloseOpenFigure closed=true (z)");
                    CloseOpenFigure(true);
                    ClearCurveState();
                    break;
                default:
                    Log.Error("[Parser] ExecuteCommand throwing FormatException for unsupported command '{Command}'", _command);
                    throw new FormatException($"Path command '{_command}' is not supported.");
            }

            Log.Debug("[Parser] ExecuteCommand completed for command='{Command}'", _command);
        }

        private void MoveTo(bool relative)
        {
            Log.Debug("[Parser] MoveTo entered relative={Relative}, current={Current}", relative, _current);
            var first = ReadPoint(relative ? _current : Vector2.Zero, relative);
            Log.Debug("[Parser] MoveTo read first point={First}", first);
            CloseOpenFigure(false);
            StartFigure(first);
            ClearCurveState();

            var implicitLineCount = 0;
            while (TryPeekNumberStart())
            {
                implicitLineCount++;
                var next = ReadPoint(_current, relative);
                Log.Debug("[Parser] MoveTo implicit line iteration {Count}, point={Point}", implicitLineCount, next);
                AddPoint(next);
            }

            Log.Debug("[Parser] MoveTo completed with {ImplicitLineCount} implicit line segments", implicitLineCount);
        }

        private void LineTo(bool relative)
        {
            Log.Debug("[Parser] LineTo entered relative={Relative}, current={Current}", relative, _current);
            EnsureFigureStarted();
            ClearCurveState();
            var pointCount = 0;
            while (TryPeekNumberStart())
            {
                pointCount++;
                var point = ReadPoint(_current, relative);
                Log.Debug("[Parser] LineTo iteration {Count}, point={Point}", pointCount, point);
                AddPoint(point);
            }

            Log.Debug("[Parser] LineTo completed with {PointCount} points", pointCount);
        }

        private void HorizontalTo(bool relative)
        {
            Log.Debug("[Parser] HorizontalTo entered relative={Relative}, current={Current}", relative, _current);
            EnsureFigureStarted();
            ClearCurveState();
            var pointCount = 0;
            while (TryPeekNumberStart())
            {
                pointCount++;
                var x = ReadNumber();
                var point = relative
                    ? new Vector2(_current.X + x, _current.Y)
                    : new Vector2(x, _current.Y);
                Log.Debug("[Parser] HorizontalTo iteration {Count}, x={X}, resulting point={Point}", pointCount, x, point);
                AddPoint(point);
            }

            Log.Debug("[Parser] HorizontalTo completed with {PointCount} points", pointCount);
        }

        private void VerticalTo(bool relative)
        {
            Log.Debug("[Parser] VerticalTo entered relative={Relative}, current={Current}", relative, _current);
            EnsureFigureStarted();
            ClearCurveState();
            var pointCount = 0;
            while (TryPeekNumberStart())
            {
                pointCount++;
                var y = ReadNumber();
                var point = relative
                    ? new Vector2(_current.X, _current.Y + y)
                    : new Vector2(_current.X, y);
                Log.Debug("[Parser] VerticalTo iteration {Count}, y={Y}, resulting point={Point}", pointCount, y, point);
                AddPoint(point);
            }

            Log.Debug("[Parser] VerticalTo completed with {PointCount} points", pointCount);
        }

        private void CubicTo(bool relative)
        {
            Log.Debug("[Parser] CubicTo entered relative={Relative}, current={Current}", relative, _current);
            EnsureFigureStarted();
            var cubicCount = 0;
            while (TryPeekNumberStart())
            {
                cubicCount++;
                var c1 = ReadPoint(_current, relative);
                var c2 = ReadPoint(_current, relative);
                var end = ReadPoint(_current, relative);
                Log.Debug("[Parser] CubicTo iteration {Count}: c1={C1}, c2={C2}, end={End}", cubicCount, c1, c2, end);
                AddBezierCubic(_current, c1, c2, end);
                _current = end;
                _lastCubicControl = c2;
                _lastQuadraticControl = null;
                _lastCurveCommand = 'C';
            }

            Log.Debug("[Parser] CubicTo completed with {CubicCount} cubic segments", cubicCount);
        }

        private void SmoothCubicTo(bool relative)
        {
            Log.Debug("[Parser] SmoothCubicTo entered relative={Relative}, current={Current}, lastCurveCommand={LastCurveCommand}, lastCubicControl={LastCubicControl}", relative, _current, _lastCurveCommand, _lastCubicControl);
            EnsureFigureStarted();
            var cubicCount = 0;
            while (TryPeekNumberStart())
            {
                cubicCount++;
                var c1 = (_lastCurveCommand == 'C' || _lastCurveCommand == 'S') && _lastCubicControl.HasValue
                    ? ReflectControlPoint(_current, _lastCubicControl.Value)
                    : _current;
                var c2 = ReadPoint(_current, relative);
                var end = ReadPoint(_current, relative);
                Log.Debug("[Parser] SmoothCubicTo iteration {Count}: computed c1={C1}, c2={C2}, end={End}", cubicCount, c1, c2, end);
                AddBezierCubic(_current, c1, c2, end);
                _current = end;
                _lastCubicControl = c2;
                _lastQuadraticControl = null;
                _lastCurveCommand = 'S';
            }

            Log.Debug("[Parser] SmoothCubicTo completed with {CubicCount} cubic segments", cubicCount);
        }

        private void QuadraticTo(bool relative)
        {
            Log.Debug("[Parser] QuadraticTo entered relative={Relative}, current={Current}", relative, _current);
            EnsureFigureStarted();
            var quadCount = 0;
            while (TryPeekNumberStart())
            {
                quadCount++;
                var c = ReadPoint(_current, relative);
                var end = ReadPoint(_current, relative);
                Log.Debug("[Parser] QuadraticTo iteration {Count}: control={Control}, end={End}", quadCount, c, end);
                AddBezierQuadratic(_current, c, end);
                _current = end;
                _lastQuadraticControl = c;
                _lastCubicControl = null;
                _lastCurveCommand = 'Q';
            }

            Log.Debug("[Parser] QuadraticTo completed with {QuadCount} quadratic segments", quadCount);
        }

        private void SmoothQuadraticTo(bool relative)
        {
            Log.Debug("[Parser] SmoothQuadraticTo entered relative={Relative}, current={Current}, lastCurveCommand={LastCurveCommand}, lastQuadraticControl={LastQuadraticControl}", relative, _current, _lastCurveCommand, _lastQuadraticControl);
            EnsureFigureStarted();
            var quadCount = 0;
            while (TryPeekNumberStart())
            {
                quadCount++;
                var control = (_lastCurveCommand == 'Q' || _lastCurveCommand == 'T') && _lastQuadraticControl.HasValue
                    ? ReflectControlPoint(_current, _lastQuadraticControl.Value)
                    : _current;
                var end = ReadPoint(_current, relative);
                Log.Debug("[Parser] SmoothQuadraticTo iteration {Count}: computed control={Control}, end={End}", quadCount, control, end);
                AddBezierQuadratic(_current, control, end);
                _current = end;
                _lastQuadraticControl = control;
                _lastCubicControl = null;
                _lastCurveCommand = 'T';
            }

            Log.Debug("[Parser] SmoothQuadraticTo completed with {QuadCount} quadratic segments", quadCount);
        }

        private void ArcTo(bool relative)
        {
            Log.Debug("[Parser] ArcTo entered relative={Relative}, current={Current}", relative, _current);
            EnsureFigureStarted();
            ClearCurveState();
            var arcCount = 0;
            while (TryPeekNumberStart())
            {
                arcCount++;
                var rx = MathF.Abs(ReadNumber());
                var ry = MathF.Abs(ReadNumber());
                var xAxisRotation = ReadNumber();
                var largeArc = ReadFlag();
                var sweep = ReadFlag();
                var end = ReadPoint(_current, relative);
                Log.Debug("[Parser] ArcTo iteration {Count}: rx={Rx}, ry={Ry}, xAxisRotation={XAxisRotation}, largeArc={LargeArc}, sweep={Sweep}, end={End}",
                    arcCount, rx, ry, xAxisRotation, largeArc, sweep, end);
                AddArc(_current, rx, ry, xAxisRotation, largeArc, sweep, end);
                _current = end;
            }

            Log.Debug("[Parser] ArcTo completed with {ArcCount} arc segments", arcCount);
        }

        private void AddArc(
            Vector2 start,
            float rx,
            float ry,
            float xAxisRotationDegrees,
            bool largeArc,
            bool sweep,
            Vector2 end)
        {
            Log.Debug("[Parser] AddArc entered: start={Start}, rx={Rx}, ry={Ry}, xAxisRotation={XAxisRotation}, largeArc={LargeArc}, sweep={Sweep}, end={End}",
                start, rx, ry, xAxisRotationDegrees, largeArc, sweep, end);
            if (Vector2.DistanceSquared(start, end) <= 0.000001f)
            {
                Log.Debug("[Parser] AddArc early exit: start and end are the same point (distance squared <= 0.000001)");
                return;
            }

            if (rx <= 0f || ry <= 0f)
            {
                Log.Warning("[Parser] AddArc degenerate: rx={Rx} or ry={Ry} is <= 0, adding end point only", rx, ry);
                AddPoint(end);
                return;
            }

            var phi = DegreesToRadians(xAxisRotationDegrees % 360f);
            var cosPhi = MathF.Cos(phi);
            var sinPhi = MathF.Sin(phi);

            var dx2 = (start.X - end.X) * 0.5f;
            var dy2 = (start.Y - end.Y) * 0.5f;
            var x1Prime = (cosPhi * dx2) + (sinPhi * dy2);
            var y1Prime = (-sinPhi * dx2) + (cosPhi * dy2);

            var rxSq = rx * rx;
            var rySq = ry * ry;
            var x1PrimeSq = x1Prime * x1Prime;
            var y1PrimeSq = y1Prime * y1Prime;

            var lambda = (x1PrimeSq / rxSq) + (y1PrimeSq / rySq);
            if (lambda > 1f)
            {
                var scale = MathF.Sqrt(lambda);
                Log.Debug("[Parser] AddArc lambda={Lambda} > 1, scaling rx={Rx} and ry={Ry} by scale={Scale}", lambda, rx, ry, scale);
                rx *= scale;
                ry *= scale;
                rxSq = rx * rx;
                rySq = ry * ry;
            }

            var numerator = (rxSq * rySq) - (rxSq * y1PrimeSq) - (rySq * x1PrimeSq);
            var denominator = (rxSq * y1PrimeSq) + (rySq * x1PrimeSq);
            var coeff = 0f;
            if (denominator > 0f)
            {
                var ratio = MathF.Max(0f, numerator / denominator);
                coeff = (largeArc == sweep ? -1f : 1f) * MathF.Sqrt(ratio);
                Log.Debug("[Parser] AddArc computed coeff={Coeff} from ratio={Ratio}, largeArc={LargeArc}, sweep={Sweep}", coeff, ratio, largeArc, sweep);
            }
            else
            {
                Log.Debug("[Parser] AddArc denominator={Denominator} <= 0, coeff stays at 0", denominator);
            }

            var cxPrime = coeff * ((rx * y1Prime) / ry);
            var cyPrime = coeff * (-(ry * x1Prime) / rx);

            var cx = (cosPhi * cxPrime) - (sinPhi * cyPrime) + ((start.X + end.X) * 0.5f);
            var cy = (sinPhi * cxPrime) + (cosPhi * cyPrime) + ((start.Y + end.Y) * 0.5f);

            var ux = (x1Prime - cxPrime) / rx;
            var uy = (y1Prime - cyPrime) / ry;
            var vx = (-x1Prime - cxPrime) / rx;
            var vy = (-y1Prime - cyPrime) / ry;

            var theta1 = MathF.Atan2(uy, ux);
            var deltaTheta = SignedAngle(ux, uy, vx, vy);

            Log.Debug("[Parser] AddArc theta1={Theta1}, deltaTheta={DeltaTheta}", theta1, deltaTheta);
            if (!sweep && deltaTheta > 0f)
            {
                Log.Debug("[Parser] AddArc adjusting deltaTheta: !sweep && deltaTheta > 0, subtracting 2*PI");
                deltaTheta -= MathF.PI * 2f;
            }
            else if (sweep && deltaTheta < 0f)
            {
                Log.Debug("[Parser] AddArc adjusting deltaTheta: sweep && deltaTheta < 0, adding 2*PI");
                deltaTheta += MathF.PI * 2f;
            }

            if (MathF.Abs(deltaTheta) <= 0.000001f)
            {
                Log.Debug("[Parser] AddArc early exit: |deltaTheta|={DeltaTheta} <= 0.000001, adding end point only", MathF.Abs(deltaTheta));
                AddPoint(end);
                return;
            }

            const float maxArcStepRadians = MathF.PI / 12f;
            var segments = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(deltaTheta) / maxArcStepRadians));
            Log.Debug("[Parser] AddArc computing {Segments} arc segments", segments);
            for (var i = 1; i <= segments; i++)
            {
                var t = i / (float)segments;
                var theta = theta1 + (deltaTheta * t);
                var cosTheta = MathF.Cos(theta);
                var sinTheta = MathF.Sin(theta);
                var x = cx + (rx * cosPhi * cosTheta) - (ry * sinPhi * sinTheta);
                var y = cy + (rx * sinPhi * cosTheta) + (ry * cosPhi * sinTheta);
                _currentPoints.Add(new Vector2(x, y));
                Log.Debug("[Parser] AddArc segment {I}/{Segments}: t={T}, theta={Theta}, point=({X}, {Y})", i, segments, t, theta, x, y);
            }

            _currentPoints[^1] = end;
            Log.Debug("[Parser] AddArc completed, final point overridden to end={End}", end);
        }

        private static float SignedAngle(float ux, float uy, float vx, float vy)
        {
            var dot = (ux * vx) + (uy * vy);
            var det = (ux * vy) - (uy * vx);
            var result = MathF.Atan2(det, dot);
            Log.Debug("[Parser] SignedAngle ux={Ux}, uy={Uy}, vx={Vx}, vy={Vy} = {Result}", ux, uy, vx, vy, result);
            return result;
        }

        private static float DegreesToRadians(float degrees)
        {
            var result = degrees * (MathF.PI / 180f);
            Log.Debug("[Parser] DegreesToRadians {Degrees} degrees = {Result} radians", degrees, result);
            return result;
        }

        private static Vector2 ReflectControlPoint(Vector2 around, Vector2 control)
        {
            var result = new Vector2((2f * around.X) - control.X, (2f * around.Y) - control.Y);
            Log.Debug("[Parser] ReflectControlPoint around={Around}, control={Control} = {Result}", around, control, result);
            return result;
        }

        private void ClearCurveState()
        {
            Log.Debug("[Parser] ClearCurveState clearing curve state, previous values: lastCubicControl={LastCubicControl}, lastQuadraticControl={LastQuadraticControl}, lastCurveCommand={LastCurveCommand}",
                _lastCubicControl, _lastQuadraticControl, _lastCurveCommand);
            _lastCubicControl = null;
            _lastQuadraticControl = null;
            _lastCurveCommand = default;
        }

        private void AddBezierQuadratic(Vector2 start, Vector2 control, Vector2 end)
        {
            Log.Debug("[Parser] AddBezierQuadratic start={Start}, control={Control}, end={End}", start, control, end);
            const int segments = 12;
            for (var i = 1; i <= segments; i++)
            {
                var t = i / (float)segments;
                var u = 1f - t;
                var point =
                    (u * u * start) +
                    (2f * u * t * control) +
                    (t * t * end);
                _currentPoints.Add(point);
                Log.Debug("[Parser] AddBezierQuadratic segment {I}/{Segments}: t={T}, point={Point}", i, segments, t, point);
            }
        }

        private void AddBezierCubic(Vector2 start, Vector2 c1, Vector2 c2, Vector2 end)
        {
            Log.Debug("[Parser] AddBezierCubic start={Start}, c1={C1}, c2={C2}, end={End}", start, c1, c2, end);
            const int segments = 16;
            for (var i = 1; i <= segments; i++)
            {
                var t = i / (float)segments;
                var u = 1f - t;
                var point =
                    (u * u * u * start) +
                    (3f * u * u * t * c1) +
                    (3f * u * t * t * c2) +
                    (t * t * t * end);
                _currentPoints.Add(point);
                Log.Debug("[Parser] AddBezierCubic segment {I}/{Segments}: t={T}, point={Point}", i, segments, t, point);
            }
        }

        private void StartFigure(Vector2 point)
        {
            Log.Debug("[Parser] StartFigure point={Point}", point);
            _currentPoints.Clear();
            _currentPoints.Add(point);
            _current = point;
            _figureStart = point;
            _hasOpenFigure = true;
            Log.Debug("[Parser] StartFigure completed: figureStart={FigureStart}, hasOpenFigure={HasOpenFigure}", _figureStart, _hasOpenFigure);
        }

        private void AddPoint(Vector2 point)
        {
            Log.Debug("[Parser] AddPoint point={Point}, currentPoints count before={Count}", point, _currentPoints.Count);
            _currentPoints.Add(point);
            _current = point;
            Log.Debug("[Parser] AddPoint completed: currentPoints count after={Count}", _currentPoints.Count);
        }

        private void CloseOpenFigure(bool closed)
        {
            Log.Debug("[Parser] CloseOpenFigure entered closed={Closed}, hasOpenFigure={HasOpenFigure}, currentPoints count={Count}",
                closed, _hasOpenFigure, _currentPoints.Count);
            if (!_hasOpenFigure)
            {
                Log.Debug("[Parser] CloseOpenFigure early exit: no open figure");
                return;
            }

            if (closed && _currentPoints.Count > 0)
            {
                var first = _currentPoints[0];
                var last = _currentPoints[^1];
                Log.Debug("[Parser] CloseOpenFigure checking closure: first={First}, last={Last}", first, last);
                if (Vector2.DistanceSquared(first, last) > 0.001f)
                {
                    Log.Debug("[Parser] CloseOpenFigure adding closing point to connect first and last");
                    _currentPoints.Add(first);
                }
            }

            if (_currentPoints.Count > 1)
            {
                var figure = new GeometryFigure(_currentPoints.ToArray(), closed);
                Log.Debug("[Parser] CloseOpenFigure adding figure to _figures: pointCount={PointCount}, closed={Closed}", figure.Points.Count, closed);
                _figures.Add(figure);
            }
            else
            {
                Log.Debug("[Parser] CloseOpenFigure not adding figure: pointCount ({Count}) <= 1", _currentPoints.Count);
            }

            _current = closed ? _figureStart : _current;
            _currentPoints.Clear();
            _hasOpenFigure = false;
            Log.Debug("[Parser] CloseOpenFigure completed: hasOpenFigure={HasOpenFigure}", _hasOpenFigure);
        }

        private void EnsureFigureStarted()
        {
            Log.Debug("[Parser] EnsureFigureStarted entered: hasOpenFigure={HasOpenFigure}, current={Current}", _hasOpenFigure, _current);
            if (_hasOpenFigure)
            {
                Log.Debug("[Parser] EnsureFigureStarted early exit: figure already open");
                return;
            }

            Log.Debug("[Parser] EnsureFigureStarted starting new figure at current={Current}", _current);
            StartFigure(_current);
        }

        private Vector2 ReadPoint(Vector2 origin, bool relative)
        {
            var x = ReadNumber();
            var y = ReadNumber();
            if (!relative)
            {
                var result = new Vector2(x, y);
                Log.Debug("[Parser] ReadPoint absolute: x={X}, y={Y} = {Result}", x, y, result);
                return result;
            }

            var relativeResult = new Vector2(origin.X + x, origin.Y + y);
            Log.Debug("[Parser] ReadPoint relative: origin={Origin}, x={X}, y={Y} = {Result}", origin, x, y, relativeResult);
            return relativeResult;
        }

        private bool ReadFlag()
        {
            Log.Debug("[Parser] ReadFlag entered at index={Index}", _index);
            SkipSeparators();
            if (_index >= _data.Length)
            {
                Log.Error("[Parser] ReadFlag throwing FormatException: unexpected end of path data");
                throw new FormatException("Unexpected end of path data while reading arc flag.");
            }

            var c = _data[_index];
            Log.Debug("[Parser] ReadFlag read char '{Char}' at index {Index}", c, _index);
            if (c == '0')
            {
                _index++;
                Log.Debug("[Parser] ReadFlag returning false for '0'");
                return false;
            }

            if (c == '1')
            {
                _index++;
                Log.Debug("[Parser] ReadFlag returning true for '1'");
                return true;
            }

            Log.Error("[Parser] ReadFlag throwing FormatException: invalid arc flag value '{Char}'", c);
            throw new FormatException($"Arc flag must be 0 or 1 near '{_data[_index..]}'.");
        }

        private float ReadNumber()
        {
            Log.Debug("[Parser] ReadNumber entered at index={Index}, dataLength={DataLength}", _index, _data.Length);
            SkipSeparators();
            if (_index >= _data.Length)
            {
                Log.Error("[Parser] ReadNumber throwing FormatException: unexpected end of path data");
                throw new FormatException("Unexpected end of path data while reading number.");
            }

            var start = _index;
            var hasDecimal = false;
            var hasExponent = false;

            if (_data[_index] == '+' || _data[_index] == '-')
            {
                _index++;
                Log.Debug("[Parser] ReadNumber consumed sign at index {Index}", _index);
            }

            var loopCount = 0;
            while (_index < _data.Length)
            {
                loopCount++;
                var c = _data[_index];
                if (char.IsDigit(c))
                {
                    _index++;
                    continue;
                }

                if (c == '.' && !hasDecimal)
                {
                    hasDecimal = true;
                    _index++;
                    continue;
                }

                if ((c == 'e' || c == 'E') && !hasExponent)
                {
                    hasExponent = true;
                    _index++;
                    if (_index < _data.Length && (_data[_index] == '+' || _data[_index] == '-'))
                    {
                        _index++;
                    }

                    continue;
                }

                break;
            }

            if (start == _index)
            {
                Log.Error("[Parser] ReadNumber throwing FormatException: no digits consumed starting at index {Start}", start);
                throw new FormatException($"Expected a number near '{_data[start..]}'.");
            }

            var token = _data[start.._index];
            var result = float.Parse(token, CultureInfo.InvariantCulture);
            Log.Debug("[Parser] ReadNumber returning {Result} from token='{Token}'", result, token);
            return result;
        }

        private bool TryPeekNumberStart()
        {
            Log.Debug("[Parser] TryPeekNumberStart entered at index={Index}, dataLength={DataLength}", _index, _data.Length);
            SkipSeparators();
            if (_index >= _data.Length)
            {
                Log.Debug("[Parser] TryPeekNumberStart returning false: index ({Index}) >= dataLength ({DataLength})", _index, _data.Length);
                return false;
            }

            var c = _data[_index];
            var result = char.IsDigit(c) || c == '-' || c == '+' || c == '.';
            Log.Debug("[Parser] TryPeekNumberStart returning {Result} for char '{Char}' at index {Index}", result, c, _index);
            return result;
        }

        private void SkipSeparators()
        {
            var skippedCount = 0;
            while (_index < _data.Length)
            {
                var c = _data[_index];
                if (char.IsWhiteSpace(c) || c == ',')
                {
                    _index++;
                    skippedCount++;
                    continue;
                }

                break;
            }

            if (skippedCount > 0)
            {
                Log.Debug("[Parser] SkipSeparators skipped {Count} separator(s), now at index {Index}", skippedCount, _index);
            }
        }
    }
}
