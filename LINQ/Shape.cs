using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LINQ;

namespace LINQ
{
    internal abstract class Shape : Object
    {
        
    }
}

namespace LINQ.Games
{
    public class Game
    {
        public Game(string name, string type, double rating, int cost)
        {
            Name = name;
            Genre = type;
            Rating = rating;
            Price = cost;
        }

        public string Name { get; }
        public string Genre { get; }
        public double Rating { get; }
        public int Price { get; }
    }
}


namespace LINQ.TwoDShapes
{
    class Circle : Shape
    {
        public override string ToString()
        {
            return "Circle";
        }
    }
    class Rectandle : Shape
    {
        public override string ToString()
        {
            return "Rectandle";
        }

    }
    class Square : Shape
    {

        public override string ToString()
        {
            return "Square";
        }
    }
    class Ellipse : Shape
    {

        public override string ToString()
        {
            return "Ellipse";
        }
    }
}


